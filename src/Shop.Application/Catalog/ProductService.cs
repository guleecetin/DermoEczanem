using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Common;
using Shop.Domain.Common;
using Shop.Domain.Entities;
using Shop.Domain.Enums;

namespace Shop.Application.Catalog;

public sealed class ProductService(IAppDbContext db)
{
    // Takviye edici gıda mevzuatının etiket/tanıtımda istediği zorunlu ifade.
    private const string SupplementNotice =
        "Takviye edici gıdalar ilaç değildir, hastalıkların önlenmesi veya tedavi edilmesi amacıyla kullanılmaz.";

    // =====================================================================
    //  LİSTELEME: filtre + arama + sıralama + sayfalama
    // =====================================================================
    public async Task<PagedResult<ProductListItem>> SearchAsync(ProductQuery q, PriceView view, CancellationToken ct)
    {
        var (page, pageSize) = Paging.Normalize(q.Page, q.PageSize);

        // IQueryable: bu satırda SQL ÇALIŞMIYOR. Sadece sorgu "tarif ediliyor".
        // Aşağıdaki her Where bu tarife bir koşul ekliyor. SQL ancak CountAsync / ToListAsync'te tek seferde çalışıyor.
        // Buna DEFERRED EXECUTION (ertelenmiş çalıştırma) denir.
        IQueryable<Product> query = db.Products.AsNoTracking();

        // Müşteri pasif ürünleri görmez, admin görür.
        if (view != PriceView.Admin)
            query = query.Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(q.Brand))
        {
            var brandSlug = q.Brand.Trim().ToLowerInvariant();
            query = query.Where(p => p.Brand.Slug == brandSlug); // EF bunu otomatik JOIN'e çevirir
        }

        if (!string.IsNullOrWhiteSpace(q.Category))
        {
            // "Cilt Bakımı" seçilince "Yüz Bakımı" altındaki ürünler de gelmeli → alt kategorileri de topla.
            var categoryIds = await CategoryWithDescendantsAsync(q.Category.Trim().ToLowerInvariant(), ct);
            if (categoryIds.Count == 0) return new PagedResult<ProductListItem>([], page, pageSize, 0);

            query = query.Where(p => categoryIds.Contains(p.CategoryId)); // SQL: "CategoryId" = ANY(@ids)
        }

        // Birden fazla etiket = hepsi olmalı (VE). "kuru-cilt,spf50" → hem kuru cilt hem SPF50.
        foreach (var tag in ParseTags(q.Tags))
            query = query.Where(p => p.Tags.Contains(tag));

        if (q.MinPrice is { } min) query = query.Where(p => p.RetailPrice >= min);
        if (q.MaxPrice is { } max) query = query.Where(p => p.RetailPrice <= max);

        if (!string.IsNullOrWhiteSpace(q.Q))
        {
            // ARAMA: Kullanıcının yazdığını da slug'a çevirip tireleri siliyoruz.
            // "laroche" → "laroche", "La Roche-Posay" slug'ı → "la-roche-posay" → "larocheposay" → eşleşir.
            // "yüz kremi" → "yuzkremi" → Türkçe karakter farkı da sorun olmaz.
            var term = Slug.From(q.Q).Replace("-", "");
            var barcode = q.Q.Trim();
            if (term.Length > 0)
                query = query.Where(p =>
                    p.Slug.Replace("-", "").Contains(term) ||
                    p.Brand.Slug.Replace("-", "").Contains(term) ||
                    p.Barcode == barcode);
        }

        // SIRALAMA: Kullanıcının gönderdiği metni asla kolon adı olarak SQL'e koymuyoruz.
        // Sadece bildiğimiz değerler kabul, bilinmeyen her şey → varsayılan. (Beyaz liste / whitelist)
        // ThenBy(Id): Aynı fiyatlı iki ürün varsa sıraları her sorguda aynı kalsın.
        // Yoksa sayfa 1'de görünen bir ürün sayfa 2'de tekrar görünebilir ya da hiç görünmeyebilir.
        query = q.Sort switch
        {
            "price_asc" => query.OrderBy(p => p.RetailPrice).ThenBy(p => p.Id),
            "price_desc" => query.OrderByDescending(p => p.RetailPrice).ThenBy(p => p.Id),
            "name" => query.OrderBy(p => p.Name).ThenBy(p => p.Id),
            _ => query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id) // "newest"
        };

        var total = await query.CountAsync(ct); // 1. SQL: SELECT COUNT(*) ... (aynı filtrelerle)

        // 2. SQL: Sadece ihtiyacımız olan kolonlar (PROJECTION). Include ile bütün Brand/Category
        // nesnelerini çekmek yerine sadece adlarını alıyoruz. Brand ve Category tek sorguda JOIN'leniyor (N+1 yok).
        var rows = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new
            {
                p.Id, p.Name, p.Slug, p.RetailPrice, p.DealerPrice, p.MinDealerQuantity, p.Stock, p.IsActive,
                BrandName = p.Brand.Name,
                CategoryName = p.Category.Name,
                ImageUrl = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault()
            })
            .ToListAsync(ct);

        // DTO'ya çevirirken görene göre alanları GİZLİYORUZ. Müşteriye giden JSON'da bayi fiyatı null.
        var showDealer = view is PriceView.Dealer or PriceView.Admin;
        var showStock = view == PriceView.Admin;

        var items = rows.Select(r => new ProductListItem(
            r.Id, r.Name, r.Slug, r.BrandName, r.CategoryName, r.RetailPrice,
            showDealer ? r.DealerPrice : null,
            showDealer ? r.MinDealerQuantity : null,
            r.Stock > 0,
            showStock ? r.Stock : null,
            r.IsActive,
            r.ImageUrl)).ToList();

        return new PagedResult<ProductListItem>(items, page, pageSize, total);
    }

    // =====================================================================
    //  DETAY
    // =====================================================================
    public Task<ProductDetail> GetBySlugAsync(string slug, PriceView view, CancellationToken ct) =>
        GetAsync(p => p.Slug == slug, view, ct);

    public Task<ProductDetail> GetByIdAsync(Guid id, PriceView view, CancellationToken ct) =>
        GetAsync(p => p.Id == id, view, ct);

    private async Task<ProductDetail> GetAsync(Expression<Func<Product, bool>> predicate, PriceView view, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking().Where(predicate);
        if (view != PriceView.Admin) query = query.Where(p => p.IsActive);

        var r = await query
            .Select(p => new
            {
                p.Id, p.Name, p.Slug, p.Description, p.Barcode, p.Type, p.RegulatoryNumber,
                p.RetailPrice, p.DealerPrice, p.MinDealerQuantity, p.Stock, p.IsActive, p.Tags,
                p.BrandId, BrandName = p.Brand.Name, BrandSlug = p.Brand.Slug,
                p.CategoryId, CategoryName = p.Category.Name, CategorySlug = p.Category.Slug,
                Images = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).ToList()
            })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ürün bulunamadı.");

        var showDealer = view is PriceView.Dealer or PriceView.Admin;

        return new ProductDetail(
            r.Id, r.Name, r.Slug, r.Description, r.Barcode, r.Type, r.RegulatoryNumber,
            r.RetailPrice,
            showDealer ? r.DealerPrice : null,
            showDealer ? r.MinDealerQuantity : null,
            r.Stock > 0,
            view == PriceView.Admin ? r.Stock : null,
            r.IsActive, r.Tags,
            r.BrandId, r.BrandName, r.BrandSlug, r.CategoryId, r.CategoryName, r.CategorySlug, r.Images,
            // YASAL: Takviye ürünlerinde zorunlu uyarı. Frontend bunu ürün sayfasında gösterecek.
            r.Type == ProductType.FoodSupplement ? SupplementNotice : null);
    }

    // =====================================================================
    //  ADMIN: ekle / güncelle / sil
    // =====================================================================
    public async Task<ProductDetail> CreateAsync(SaveProductRequest req, CancellationToken ct)
    {
        await EnsureBrandAndCategoryExistAsync(req.BrandId, req.CategoryId, ct);

        // Bütün iş kuralları (ilaç yok, ÜTS zorunlu, fiyat > 0, barkod formatı) entity'nin içinde.
        var product = Product.Create(req.Name, req.Description, req.Barcode, req.Type, req.RegulatoryNumber,
            req.RetailPrice, req.DealerPrice, req.Stock, req.BrandId, req.CategoryId);
        product.SetPrices(req.RetailPrice, req.DealerPrice, req.MinDealerQuantity);
        product.SetTags(req.Tags ?? []);
        if (!req.IsActive) product.Deactivate();

        await EnsureUniqueAsync(product.Slug, product.Barcode, exceptId: null, ct);

        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(product.Id, PriceView.Admin, ct);
    }

    public async Task<ProductDetail> UpdateAsync(Guid id, SaveProductRequest req, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException("Ürün bulunamadı.");

        await EnsureBrandAndCategoryExistAsync(req.BrandId, req.CategoryId, ct);

        product.UpdateDetails(req.Name, req.Description, req.Type, req.RegulatoryNumber);
        product.SetBarcode(req.Barcode);
        product.Assign(req.BrandId, req.CategoryId);
        product.SetPrices(req.RetailPrice, req.DealerPrice, req.MinDealerQuantity);
        product.SetStock(req.Stock);
        product.SetTags(req.Tags ?? []);
        if (req.IsActive) product.Activate(); else product.Deactivate();

        await EnsureUniqueAsync(product.Slug, product.Barcode, exceptId: id, ct);

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, PriceView.Admin, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
                      ?? throw new NotFoundException("Ürün bulunamadı.");

        // Soft delete: eski siparişlerdeki OrderItem'lar bu ürüne bağlı kalmaya devam eder.
        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
    }

    // =====================================================================
    //  Yardımcılar
    // =====================================================================
    private async Task<List<Guid>> CategoryWithDescendantsAsync(string slug, CancellationToken ct)
    {
        var all = await db.Categories.AsNoTracking()
            .Select(c => new { c.Id, c.ParentId, c.Slug })
            .ToListAsync(ct);

        var root = all.FirstOrDefault(c => c.Slug == slug);
        if (root is null) return [];

        var byParent = all.ToLookup(c => c.ParentId);
        var result = new HashSet<Guid>();
        var stack = new Stack<Guid>([root.Id]);

        // Ağaçta aşağı doğru gez (DFS). HashSet sayesinde bozuk veride bile sonsuz döngü olmaz.
        while (stack.Count > 0)
        {
            var id = stack.Pop();
            if (!result.Add(id)) continue;
            foreach (var child in byParent[id]) stack.Push(child.Id);
        }
        return result.ToList();
    }

    private static List<string> ParseTags(string? tags) =>
        string.IsNullOrWhiteSpace(tags)
            ? []
            : tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                  .Select(t => t.ToLowerInvariant())
                  .Distinct()
                  .Take(10) // En fazla 10 etiket filtresi: sınırsız Where eklenmesin
                  .ToList();

    private async Task EnsureBrandAndCategoryExistAsync(Guid brandId, Guid categoryId, CancellationToken ct)
    {
        if (!await db.Brands.AnyAsync(b => b.Id == brandId, ct))
            throw new DomainException("Seçilen marka bulunamadı.");
        if (!await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            throw new DomainException("Seçilen kategori bulunamadı.");
    }

    private async Task EnsureUniqueAsync(string slug, string barcode, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Barcode == barcode && p.Id != exceptId, ct))
            throw new ConflictException("Bu barkodla kayıtlı başka bir ürün var.");
        if (await db.Products.AnyAsync(p => p.Slug == slug && p.Id != exceptId, ct))
            throw new ConflictException("Bu isimde bir ürün zaten var. Adı ayırt edici yapın (ör. hacim ekleyin: \"200 ml\").");
    }
}
