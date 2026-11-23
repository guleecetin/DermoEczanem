using Shop.Domain.Enums;

namespace Shop.Application.Catalog;

/// <summary>
/// Listeleme filtresi. URL'den gelir:
/// /api/products?q=serum&amp;brand=la-roche-posay&amp;category=cilt-bakimi&amp;tags=kuru-cilt,spf50&amp;minPrice=100&amp;maxPrice=500&amp;sort=price_asc&amp;page=2&amp;pageSize=20
/// Hepsi opsiyonel (nullable): gönderilmeyen filtre uygulanmaz.
/// </summary>
public sealed record ProductQuery(
    string? Q,
    string? Brand,
    string? Category,
    string? Tags,
    decimal? MinPrice,
    decimal? MaxPrice,
    string? Sort,
    int? Page,
    int? PageSize);

/// <summary>
/// Liste kartı. Nullable alanlar görene göre dolar:
/// DealerPrice / MinDealerQuantity → sadece onaylı bayi ve admin
/// Stock → sadece admin. Müşteri sadece "stokta var mı" görür (InStock).
/// Neden? Kesin stok adedi rakiplerin işine yarayan ticari bir bilgi.
/// </summary>
public sealed record ProductListItem(
    Guid Id,
    string Name,
    string Slug,
    string BrandName,
    string CategoryName,
    decimal RetailPrice,
    decimal? DealerPrice,
    int? MinDealerQuantity,
    bool InStock,
    int? Stock,
    bool IsActive,
    string? ImageUrl);

public sealed record ProductDetail(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    string Barcode,
    ProductType Type,
    string? RegulatoryNumber,
    decimal RetailPrice,
    decimal? DealerPrice,
    int? MinDealerQuantity,
    bool InStock,
    int? Stock,
    bool IsActive,
    IReadOnlyList<string> Tags,
    Guid BrandId,
    string BrandName,
    string BrandSlug,
    Guid CategoryId,
    string CategoryName,
    string CategorySlug,
    IReadOnlyList<string> Images,
    string? LegalNotice);

/// <summary>Admin'in ürün ekleme/güncelleme formu. Id, Slug, CreatedAt YOK: onları sunucu belirler (over-posting koruması).</summary>
public sealed record SaveProductRequest(
    string Name,
    string Description,
    string Barcode,
    ProductType Type,
    string? RegulatoryNumber,
    decimal RetailPrice,
    decimal DealerPrice,
    int MinDealerQuantity,
    int Stock,
    Guid BrandId,
    Guid CategoryId,
    List<string>? Tags,
    bool IsActive);
