using Shop.Domain.Common;
using Shop.Domain.Enums;

namespace Shop.Domain.Entities;

/// <summary>
/// "Rich domain model": setter'lar private, değişiklik sadece metotlarla yapılır.
/// Böylece fiyatı 0 yapmak, regülasyon numarasız ürün eklemek gibi hatalar
/// hangi controller'dan gelirse gelsin burada durur. (Mukada'daki 0,00 TL ürün burada imkansız.)
/// </summary>
public class Product : BaseEntity
{
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string Barcode { get; private set; } = null!;   // EAN-13, tekil
    public ProductType Type { get; private set; }

    /// <summary>
    /// YASAL: Kozmetik/dermokozmetik için ÜTS bildirim no,
    /// takviye için Tarım ve Orman Bakanlığı onay/kayıt no. Boş olamaz.
    /// </summary>
    public string? RegulatoryNumber { get; private set; }

    // decimal: para için float/double ASLA kullanılmaz (0.1 + 0.2 != 0.3 sorunu)
    public decimal RetailPrice { get; private set; }
    public decimal DealerPrice { get; private set; }
    public int MinDealerQuantity { get; private set; } = 1; // Bayi en az kaç adet alır

    public int Stock { get; private set; }
    public bool IsActive { get; private set; } = true;

    public Guid BrandId { get; private set; }
    public Brand Brand { get; private set; } = null!;
    public Guid CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;

    // Filtreler için: "Kuru cilt", "SPF50" gibi etiketler. Kategori ağacını şişirmek yerine bunları kullanıyoruz.
    public List<string> Tags { get; private set; } = [];

    private readonly List<ProductImage> _images = [];
    public IReadOnlyCollection<ProductImage> Images => _images.AsReadOnly();

    private Product() { } // EF Core için

    public static Product Create(
        string name, string description, string barcode, ProductType type,
        string? regulatoryNumber, decimal retailPrice, decimal dealerPrice,
        int stock, Guid brandId, Guid categoryId)
    {
        var p = new Product();
        p.SetBarcode(barcode);
        p.Assign(brandId, categoryId);
        p.UpdateDetails(name, description, type, regulatoryNumber);
        p.SetPrices(retailPrice, dealerPrice, 1);
        p.SetStock(stock);
        return p;
    }

    public void UpdateDetails(string name, string description, ProductType type, string? regulatoryNumber)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Ürün adı boş olamaz.");
        if (name.Trim().Length > 250) throw new DomainException("Ürün adı en fazla 250 karakter olabilir.");
        if (string.IsNullOrWhiteSpace(description)) throw new DomainException("Ürün açıklaması boş olamaz.");

        // Enum'a dışarıdan (ör. JSON'dan 99) geçersiz sayı gelebilir, onu da yakalıyoruz.
        if (!Enum.IsDefined(type)) throw new DomainException("Geçersiz ürün tipi.");

        bool needsRegulatoryNo = type is ProductType.Cosmetic or ProductType.Dermocosmetic or ProductType.FoodSupplement;
        if (needsRegulatoryNo && string.IsNullOrWhiteSpace(regulatoryNumber))
            throw new DomainException("Kozmetik ve takviye ürünlerde ÜTS / bakanlık kayıt numarası zorunludur.");

        Name = name.Trim();
        Slug = Common.Slug.From(name);
        Description = description;
        Type = type;
        RegulatoryNumber = regulatoryNumber?.Trim();
    }

    /// <summary>Barkod: EAN-8 / EAN-13 / GTIN-14 → 8 ile 14 arası rakam.</summary>
    public void SetBarcode(string barcode)
    {
        var b = (barcode ?? "").Trim();
        if (b.Length is < 8 or > 14 || !b.All(char.IsAsciiDigit))
            throw new DomainException("Barkod 8-14 haneli ve sadece rakam olmalıdır.");
        Barcode = b;
    }

    public void Assign(Guid brandId, Guid categoryId)
    {
        if (brandId == Guid.Empty || categoryId == Guid.Empty)
            throw new DomainException("Ürünün markası ve kategorisi seçilmelidir.");
        BrandId = brandId;
        CategoryId = categoryId;
    }

    public void SetPrices(decimal retail, decimal dealer, int minDealerQty)
    {
        if (retail <= 0 || dealer <= 0) throw new DomainException("Fiyat 0 veya negatif olamaz.");
        if (dealer > retail) throw new DomainException("Bayi fiyatı perakende fiyattan yüksek olamaz.");
        if (minDealerQty < 1) throw new DomainException("Minimum bayi adedi en az 1 olmalı.");

        RetailPrice = retail;
        DealerPrice = dealer;
        MinDealerQuantity = minDealerQty;
    }

    public void SetStock(int stock)
    {
        if (stock < 0) throw new DomainException("Stok negatif olamaz.");
        Stock = stock;
    }

    /// <summary>
    /// Sipariş anında stok düşer. Aynı anda iki kişi son ürünü alırsa ne olur?
    /// Cevap: ProductConfiguration'daki concurrency token (Postgres xmin). İkinci kayıt hata alır.
    /// Mülakatta "race condition'ı nasıl çözdün?" sorusunun cevabı bu.
    /// </summary>
    public void DecreaseStock(int quantity)
    {
        if (quantity <= 0) throw new DomainException("Adet pozitif olmalı.");
        if (Stock < quantity) throw new DomainException($"{Name} için yeterli stok yok.");
        Stock -= quantity;
    }

    /// <summary>Sipariş iptal edilince stok geri eklenir.</summary>
    public void IncreaseStock(int quantity)
    {
        if (quantity <= 0) throw new DomainException("Adet pozitif olmalı.");
        Stock += quantity;
    }

    public decimal PriceFor(CustomerType customerType) =>
        customerType == CustomerType.Dealer ? DealerPrice : RetailPrice;

    public const int MaxImages = 8;

    /// <summary>Yeni görsel en sona eklenir. İlk görsel (en küçük SortOrder) vitrinde kapak olur.</summary>
    public ProductImage AddImage(string url)
    {
        var active = _images.Where(i => !i.IsDeleted).ToList();
        if (active.Count >= MaxImages)
            throw new DomainException($"Bir ürüne en fazla {MaxImages} görsel eklenebilir.");

        var image = new ProductImage(Id, url, active.Count == 0 ? 0 : active.Max(i => i.SortOrder) + 1);
        _images.Add(image);
        return image;
    }

    /// <summary>
    /// Soft delete: satır silinmez, IsDeleted işaretlenir; global query filter sayesinde artık hiçbir sorguda görünmez.
    /// Listeden Remove() etmiyoruz: o zaman EF "orphan" diye fiziksel DELETE üretmeye çalışırdı.
    /// </summary>
    public void RemoveImage(Guid imageId)
    {
        var image = _images.FirstOrDefault(i => i.Id == imageId && !i.IsDeleted)
                    ?? throw new DomainException("Görsel bulunamadı.");
        image.IsDeleted = true;
    }

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;
    public void SetTags(IEnumerable<string> tags) =>
        Tags = tags.Select(t => t.Trim().ToLowerInvariant()).Where(t => t.Length > 0).Distinct().ToList();
}

public class ProductImage : BaseEntity
{
    public Guid ProductId { get; private set; }
    public string Url { get; private set; } = null!;
    public int SortOrder { get; private set; }

    private ProductImage() { }
    internal ProductImage(Guid productId, string url, int sortOrder)
    {
        ProductId = productId;
        Url = url;
        SortOrder = sortOrder;
    }
}
