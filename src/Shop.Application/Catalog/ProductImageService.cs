using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Common;
using Shop.Domain.Common;

namespace Shop.Application.Catalog;

public sealed record ProductImageDto(Guid Id, string Url, int SortOrder);

/// <summary>
/// Ürün görselleri. Bayi belgesinin TERSİ: görseller herkese açık olmalı.
/// Ama aynı güvenlik kuralları geçerli: boyut sınırı, uzantı beyaz listesi, magic bytes, rastgele isim.
/// </summary>
public sealed class ProductImageService(IAppDbContext db, IFileStorage storage)
{
    public const string Folder = "product-images";              // Diskte: App_Data/uploads/product-images/
    private const string PublicPrefix = "/media/";              // Tarayıcıda: /media/product-images/abc.jpg
    private const long MaxBytes = 5 * 1024 * 1024;              // 5 MB

    // SVG YOK: SVG bir XML dosyasıdır ve içine <script> yazılabilir. Bizim alan adımızdan sunulursa stored XSS olur.
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    public async Task<IReadOnlyList<ProductImageDto>> ListAsync(Guid productId, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct))
            throw new NotFoundException("Ürün bulunamadı.");

        return await db.Products.AsNoTracking()
            .Where(p => p.Id == productId)
            .SelectMany(p => p.Images)
            .OrderBy(i => i.SortOrder)
            .Select(i => new ProductImageDto(i.Id, i.Url, i.SortOrder))
            .ToListAsync(ct);
    }

    public async Task<ProductImageDto> AddAsync(Guid productId, Stream content, long length, string fileName, CancellationToken ct)
    {
        var product = await db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == productId, ct)
                      ?? throw new NotFoundException("Ürün bulunamadı.");

        // 1) Boyut
        if (length <= 0) throw new DomainException("Dosya boş.");
        if (length > MaxBytes) throw new DomainException("Görsel en fazla 5 MB olabilir.");

        // 2) Uzantı (beyaz liste)
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new DomainException("Sadece JPG, PNG veya WebP yükleyebilirsiniz.");

        // 3) İçerik (magic bytes)
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (!FileSignatures.Matches(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), extension))
            throw new DomainException("Dosyanın içeriği uzantısıyla uyuşmuyor.");

        // 4) Rastgele isimle diske kaydet → "product-images/3f2a....jpg"
        buffer.Position = 0;
        var key = await storage.SaveAsync(buffer, extension == ".jpeg" ? ".jpg" : extension, Folder, ct);

        // 5) Veritabanına kaydet.
        // DİKKAT: Dosya sistemi veritabanı transaction'ına dahil DEĞİL. Dosya diske yazıldı ama SaveChanges
        // patlarsa (en fazla 8 görsel kuralı, DB bağlantısı koptu...) diskte sahipsiz bir dosya kalır.
        // Çözüm: telafi (compensation) — hata olursa yazdığımız dosyayı geri siliyoruz.
        try
        {
            var image = product.AddImage(PublicPrefix + key);
            await db.SaveChangesAsync(ct);
            return new ProductImageDto(image.Id, image.Url, image.SortOrder);
        }
        catch
        {
            await storage.DeleteAsync(key, CancellationToken.None); // İstek iptal edilmiş olsa bile temizle
            throw;
        }
    }

    public async Task RemoveAsync(Guid productId, Guid imageId, CancellationToken ct)
    {
        var product = await db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == productId, ct)
                      ?? throw new NotFoundException("Ürün bulunamadı.");

        product.RemoveImage(imageId); // Soft delete; dosya diskte kalır (geri almak istersek diye)
        await db.SaveChangesAsync(ct);
    }
}
