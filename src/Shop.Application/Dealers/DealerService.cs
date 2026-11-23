using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Auth;
using Shop.Application.Common;
using Shop.Domain.Common;
using Shop.Domain.Entities;
using Shop.Domain.Enums;

namespace Shop.Application.Dealers;

public sealed record DealerApplyRequest(string CompanyName, string TaxNumber, string TaxOffice, string Phone, string Address);
public sealed record RejectDealerRequest(string Reason);

public sealed record DealerDto(
    Guid Id,
    Guid UserId,
    string CompanyName,
    string TaxNumber,
    string TaxOffice,
    string Phone,
    string Address,
    DealerStatus Status,
    bool HasDocument,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    string? RejectionReason);

public sealed record DealerDocument(Stream Content, string ContentType, string FileName);

public sealed class DealerService(IAppDbContext db, IFileStorage storage, IUserRoleService roles)
{
    private const long MaxDocumentBytes = 5 * 1024 * 1024; // 5 MB

    // ---------------- BAYİ TARAFI ----------------

    public async Task<DealerDto> ApplyAsync(Guid userId, DealerApplyRequest req, CancellationToken ct)
    {
        if (await db.Dealers.AnyAsync(d => d.UserId == userId, ct))
            throw new ConflictException("Zaten bir bayi başvurunuz var.");

        var dealer = new Dealer(userId, req.CompanyName, req.TaxNumber, req.TaxOffice, req.Phone, req.Address);

        if (await db.Dealers.AnyAsync(d => d.TaxNumber == dealer.TaxNumber, ct))
            throw new ConflictException("Bu vergi numarasıyla kayıtlı bir bayi var.");

        db.Dealers.Add(dealer);
        await db.SaveChangesAsync(ct);
        return ToDto(dealer);
    }

    public async Task<DealerDto> GetMineAsync(Guid userId, CancellationToken ct)
    {
        var dealer = await db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.UserId == userId, ct)
                     ?? throw new NotFoundException("Bayi başvurunuz bulunmuyor.");
        return ToDto(dealer);
    }

    /// <summary>
    /// DOSYA YÜKLEME GÜVENLİĞİ — 4 katman:
    ///  1) Boyut sınırı      → 5 MB üstü reddedilir (diski doldurma / DoS).
    ///  2) Uzantı beyaz listesi → sadece .pdf .jpg .jpeg .png. (.exe, .html, .svg asla.)
    ///  3) İçerik kontrolü (magic bytes) → "virus.exe"nin adını "belge.pdf" yapmak yetmez,
    ///     dosyanın İLK BYTE'LARI gerçekten PDF/JPEG/PNG imzası taşımalı.
    ///  4) Rastgele isim     → kullanıcının verdiği dosya adı ASLA kullanılmaz ("../../appsettings.json" gibi
    ///     bir adla sunucudaki başka dosyanın üzerine yazılamaz → path traversal koruması).
    /// </summary>
    public async Task UploadDocumentAsync(Guid userId, Stream content, long length, string fileName, CancellationToken ct)
    {
        var dealer = await db.Dealers.FirstOrDefaultAsync(d => d.UserId == userId, ct)
                     ?? throw new NotFoundException("Önce bayi başvurusu yapmalısınız.");

        // 1) Boyut
        if (length <= 0) throw new DomainException("Dosya boş.");
        if (length > MaxDocumentBytes) throw new DomainException("Dosya en fazla 5 MB olabilir.");

        // 2) Uzantı
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".jpg" or ".jpeg" or ".png"))
            throw new DomainException("Sadece PDF, JPG veya PNG yükleyebilirsiniz.");

        // 3) İçerik: dosyayı belleğe al (en fazla 5 MB), ilk byte'lara bak
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (!HasValidSignature(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), extension))
            throw new DomainException("Dosyanın içeriği uzantısıyla uyuşmuyor.");

        // 4) Rastgele isimle kaydet
        buffer.Position = 0;
        var key = await storage.SaveAsync(buffer, extension == ".jpeg" ? ".jpg" : extension, "dealer-docs", ct);

        dealer.AttachDocument(key);
        await db.SaveChangesAsync(ct);
    }

    // ---------------- ADMIN TARAFI ----------------

    public async Task<PagedResult<DealerDto>> ListAsync(DealerStatus? status, int? page, int? pageSize, CancellationToken ct)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var query = db.Dealers.AsNoTracking();
        if (status is not null) query = query.Where(d => d.Status == status);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id) // En eski başvuru en üstte: sırası gelen önce incelenir
            .Skip((p - 1) * size).Take(size)
            .ToListAsync(ct);

        return new PagedResult<DealerDto>(items.Select(ToDto).ToList(), p, size, total);
    }

    public async Task<DealerDocument> OpenDocumentAsync(Guid dealerId, CancellationToken ct)
    {
        var dealer = await db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.Id == dealerId, ct)
                     ?? throw new NotFoundException("Bayi bulunamadı.");
        if (dealer.DocumentUrl is null) throw new NotFoundException("Bu bayi henüz belge yüklemedi.");

        var stream = await storage.OpenReadAsync(dealer.DocumentUrl, ct)
                     ?? throw new NotFoundException("Belge dosyası bulunamadı.");

        var ext = Path.GetExtension(dealer.DocumentUrl);
        var contentType = ext == ".pdf" ? "application/pdf" : ext == ".png" ? "image/png" : "image/jpeg";
        return new DealerDocument(stream, contentType, $"bayi-belge-{dealer.TaxNumber}{ext}");
    }

    public async Task<DealerDto> ApproveAsync(Guid dealerId, Guid adminId, CancellationToken ct)
    {
        var dealer = await FindAsync(dealerId, ct);
        dealer.Approve(adminId);                                 // Kural kontrolü entity'de (belge var mı, durum Pending mi)
        await db.SaveChangesAsync(ct);

        // Kullanıcıya Dealer rolü ver. Kullanıcı bir sonraki token yenilemesinde (en geç 15 dk) bayi fiyatlarını görür.
        await roles.AddToRoleAsync(dealer.UserId, Roles.Dealer, ct);
        return ToDto(dealer);
    }

    public async Task<DealerDto> RejectAsync(Guid dealerId, Guid adminId, string reason, CancellationToken ct)
    {
        var dealer = await FindAsync(dealerId, ct);
        dealer.Reject(adminId, reason);
        await db.SaveChangesAsync(ct);
        return ToDto(dealer);
    }

    /// <summary>
    /// Askıya alma: Rolü SİLMİYORUZ. PriceViewResolver her istekte Status'a baktığı için
    /// askıya alınan bayi bir sonraki isteğinde bayi fiyatını kaybeder. Rol silmeye gerek kalmaz.
    /// </summary>
    public async Task<DealerDto> SuspendAsync(Guid dealerId, Guid adminId, CancellationToken ct)
    {
        var dealer = await FindAsync(dealerId, ct);
        dealer.Suspend(adminId);
        await db.SaveChangesAsync(ct);
        return ToDto(dealer);
    }

    public async Task<DealerDto> ReactivateAsync(Guid dealerId, Guid adminId, CancellationToken ct)
    {
        var dealer = await FindAsync(dealerId, ct);
        dealer.Reactivate(adminId);
        await db.SaveChangesAsync(ct);
        return ToDto(dealer);
    }

    // ---------------- Yardımcılar ----------------

    private async Task<Dealer> FindAsync(Guid id, CancellationToken ct) =>
        await db.Dealers.FirstOrDefaultAsync(d => d.Id == id, ct)
        ?? throw new NotFoundException("Bayi bulunamadı.");

    /// <summary>Dosya türlerinin "imzası" (magic bytes): dosyanın başındaki sabit byte'lar.</summary>
    private static readonly byte[] PdfSignature = [0x25, 0x50, 0x44, 0x46];                          // "%PDF"
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];  // ".PNG...."
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    private static bool HasValidSignature(ReadOnlySpan<byte> data, string extension) => extension switch
    {
        ".pdf" => data.StartsWith(PdfSignature),
        ".png" => data.StartsWith(PngSignature),
        ".jpg" or ".jpeg" => data.StartsWith(JpegSignature),
        _ => false
    };

    private static DealerDto ToDto(Dealer d) => new(
        d.Id, d.UserId, d.CompanyName, d.TaxNumber, d.TaxOffice, d.Phone, d.Address,
        d.Status, d.DocumentUrl is not null, d.CreatedAt, d.ReviewedAt, d.RejectionReason);
}
