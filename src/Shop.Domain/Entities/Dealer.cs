using Shop.Domain.Common;
using Shop.Domain.Enums;

namespace Shop.Domain.Entities;

/// <summary>
/// B2B bayi. Kullanıcı hesabı (Identity) ayrı tabloda; bayi bilgisi burada,
/// UserId ile bağlanıyor. Böylece Identity'yi domain'e bulaştırmıyoruz.
///
/// DURUM MAKİNESİ (sadece bu geçişlere izin var):
///   Pending  ──Approve──▶ Approved ──Suspend──▶ Suspended ──Reactivate──▶ Approved
///      │
///      └──Reject──▶ Rejected ──(yeni belge yükler)──▶ Pending
/// </summary>
public class Dealer : BaseEntity
{
    public Guid UserId { get; private set; }
    public string CompanyName { get; private set; } = null!;
    public string TaxNumber { get; private set; } = null!;   // Vergi no, tekil
    public string TaxOffice { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Address { get; private set; } = null!;

    /// <summary>Belgenin depodaki anahtarı (dosya yolu değil). Dosya herkese açık bir URL'de DURMUYOR.</summary>
    public string? DocumentUrl { get; private set; }

    public DealerStatus Status { get; private set; } = DealerStatus.Pending;
    public Guid? ReviewedByAdminId { get; private set; }     // Audit: kim onayladı/reddetti
    public DateTime? ReviewedAt { get; private set; }
    public string? RejectionReason { get; private set; }

    private Dealer() { }

    public Dealer(Guid userId, string companyName, string taxNumber, string taxOffice, string phone, string address)
    {
        var tax = (taxNumber ?? "").Trim();
        if (tax.Length is not (10 or 11) || !tax.All(char.IsAsciiDigit))
            throw new DomainException("Vergi numarası 10, TC kimlik no 11 haneli olmalıdır.");

        UserId = userId;
        TaxNumber = tax;
        CompanyName = Required(companyName, "Firma adı", 200);
        TaxOffice = Required(taxOffice, "Vergi dairesi", 100);
        Phone = Required(phone, "Telefon", 20);
        Address = Required(address, "Adres", 500);
    }

    public void AttachDocument(string storageKey)
    {
        if (Status is DealerStatus.Approved or DealerStatus.Suspended)
            throw new DomainException("Onaylanmış bayi belgesini değiştiremez. Destekle iletişime geçin.");

        DocumentUrl = storageKey;

        // Reddedilen bayi yeni belge yüklerse başvurusu tekrar incelemeye düşer.
        if (Status == DealerStatus.Rejected)
        {
            Status = DealerStatus.Pending;
            RejectionReason = null;
        }
    }

    public void Approve(Guid adminId)
    {
        if (Status != DealerStatus.Pending) throw new DomainException("Sadece incelemedeki başvurular onaylanabilir.");
        if (DocumentUrl is null) throw new DomainException("Belge yüklenmeden bayi onaylanamaz.");
        Review(DealerStatus.Approved, adminId, reason: null);
    }

    public void Reject(Guid adminId, string reason)
    {
        if (Status != DealerStatus.Pending) throw new DomainException("Sadece incelemedeki başvurular reddedilebilir.");
        Review(DealerStatus.Rejected, adminId, Required(reason, "Red sebebi", 500));
    }

    public void Suspend(Guid adminId)
    {
        if (Status != DealerStatus.Approved) throw new DomainException("Sadece onaylı bayi askıya alınabilir.");
        Review(DealerStatus.Suspended, adminId, reason: null);
    }

    public void Reactivate(Guid adminId)
    {
        if (Status != DealerStatus.Suspended) throw new DomainException("Sadece askıdaki bayi tekrar aktif edilebilir.");
        Review(DealerStatus.Approved, adminId, reason: null);
    }

    public bool CanSeeDealerPrices => Status == DealerStatus.Approved;

    private void Review(DealerStatus status, Guid adminId, string? reason)
    {
        Status = status;
        ReviewedByAdminId = adminId;
        ReviewedAt = DateTime.UtcNow;
        RejectionReason = reason;
    }

    private static string Required(string? value, string field, int max)
    {
        var v = (value ?? "").Trim();
        if (v.Length == 0) throw new DomainException($"{field} zorunludur.");
        if (v.Length > max) throw new DomainException($"{field} en fazla {max} karakter olabilir.");
        return v;
    }
}
