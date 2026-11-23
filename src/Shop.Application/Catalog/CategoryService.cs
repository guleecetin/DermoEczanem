using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Common;
using Shop.Domain.Common;
using Shop.Domain.Entities;

namespace Shop.Application.Catalog;

/// <summary>Ağaç düğümü: her kategori kendi alt kategorilerini taşır.</summary>
public sealed record CategoryNode(Guid Id, string Name, string Slug, int SortOrder, Guid? ParentId, IReadOnlyList<CategoryNode> Children);
public sealed record SaveCategoryRequest(string Name, Guid? ParentId, int SortOrder);

public sealed class CategoryService(IAppDbContext db)
{
    /// <summary>
    /// Bütün kategorileri TEK sorguyla çekip ağacı bellekte kuruyoruz.
    /// Alternatif: her kategori için alt kategorileri ayrı sorgulamak → 50 kategori = 50 sorgu (N+1 problemi).
    /// Kategori sayısı küçük (yüzlerle ifade edilir), bu yüzden hepsini çekmek en hızlısı.
    /// </summary>
    public async Task<IReadOnlyList<CategoryNode>> TreeAsync(CancellationToken ct)
    {
        var all = await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new { c.Id, c.Name, c.Slug, c.SortOrder, c.ParentId })
            .ToListAsync(ct);

        // ParentId'ye göre grupla: byParent[null] = kök kategoriler, byParent[x] = x'in çocukları
        var byParent = all.ToLookup(c => c.ParentId);

        // Recursive (kendini çağıran) fonksiyon: her düğüm kendi çocuklarını kuruyor.
        List<CategoryNode> Build(Guid? parentId) =>
            byParent[parentId]
                .Select(c => new CategoryNode(c.Id, c.Name, c.Slug, c.SortOrder, c.ParentId, Build(c.Id)))
                .ToList();

        return Build(null);
    }

    public async Task<CategoryNode> CreateAsync(SaveCategoryRequest req, CancellationToken ct)
    {
        if (req.ParentId is not null) await EnsureExistsAsync(req.ParentId.Value, ct);

        var category = new Category(req.Name, req.ParentId, req.SortOrder);
        await EnsureSlugIsFreeAsync(category.Slug, exceptId: null, ct);

        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);
        return ToNode(category);
    }

    public async Task<CategoryNode> UpdateAsync(Guid id, SaveCategoryRequest req, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw new NotFoundException("Kategori bulunamadı.");

        category.Update(req.Name, req.SortOrder);

        if (req.ParentId != category.ParentId)
        {
            if (req.ParentId is not null) await EnsureExistsAsync(req.ParentId.Value, ct);
            await EnsureNoCycleAsync(id, req.ParentId, ct);
            category.MoveTo(req.ParentId);
        }

        await EnsureSlugIsFreeAsync(category.Slug, exceptId: id, ct);
        await db.SaveChangesAsync(ct);
        return ToNode(category);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw new NotFoundException("Kategori bulunamadı.");

        if (await db.Categories.AnyAsync(c => c.ParentId == id, ct))
            throw new DomainException("Bu kategorinin alt kategorileri var. Önce onları taşıyın veya silin.");

        if (await db.Products.AnyAsync(p => p.CategoryId == id, ct))
            throw new DomainException("Bu kategoride ürünler var. Önce ürünleri başka kategoriye taşıyın.");

        db.Categories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// DÖNGÜ KONTROLÜ: "Cilt Bakımı"nı kendi alt kategorisi olan "Serum"un altına taşırsak
    /// Cilt Bakımı → Serum → Cilt Bakımı → ... sonsuz döngü olur, ağaç kurulamaz.
    /// Yeni üst kategoriden başlayıp köke kadar yukarı çıkıyoruz. Yolda kendimizi görürsek döngü var.
    /// </summary>
    private async Task EnsureNoCycleAsync(Guid categoryId, Guid? newParentId, CancellationToken ct)
    {
        var parentOf = await db.Categories.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.ParentId, ct);

        var current = newParentId;
        for (var depth = 0; current is not null && depth < 100; depth++) // 100: bozuk veride sonsuz döngüye girmemek için
        {
            if (current == categoryId)
                throw new DomainException("Kategori kendi alt kategorisinin altına taşınamaz.");
            current = parentOf.GetValueOrDefault(current.Value);
        }
    }

    private async Task EnsureExistsAsync(Guid id, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == id, ct))
            throw new DomainException("Üst kategori bulunamadı.");
    }

    private async Task EnsureSlugIsFreeAsync(string slug, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Categories.AnyAsync(c => c.Slug == slug && c.Id != exceptId, ct))
            throw new ConflictException("Bu isimde bir kategori zaten var. Ayırt edici bir ad verin (ör. \"Saç Serumu\").");
    }

    private static CategoryNode ToNode(Category c) => new(c.Id, c.Name, c.Slug, c.SortOrder, c.ParentId, []);
}
