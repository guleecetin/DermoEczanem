using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Common;
using Shop.Domain.Common;
using Shop.Domain.Entities;

namespace Shop.Application.Catalog;

// DTO = Data Transfer Object. API'nin dışarıya gönderdiği şekil.
// Entity'yi (Brand) direkt döndürmüyoruz: IsDeleted, CreatedAt gibi iç alanlar dışarı sızmasın,
// entity değişince API sözleşmesi de istemeden değişmesin.
public sealed record BrandDto(Guid Id, string Name, string Slug, string? LogoUrl);
public sealed record SaveBrandRequest(string Name, string? LogoUrl);

public sealed class BrandService(IAppDbContext db)
{
    public async Task<IReadOnlyList<BrandDto>> ListAsync(CancellationToken ct) =>
        await db.Brands
            .AsNoTracking()   // Sadece okuyacağız, değiştirmeyeceğiz: EF değişiklik takibi yapmasın, daha hızlı
            .OrderBy(b => b.Name)
            .Select(b => new BrandDto(b.Id, b.Name, b.Slug, b.LogoUrl)) // SQL'de sadece bu 4 kolon seçilir
            .ToListAsync(ct);

    public async Task<BrandDto> CreateAsync(SaveBrandRequest req, CancellationToken ct)
    {
        var brand = new Brand(req.Name, req.LogoUrl); // Kurallar (boş ad, uzunluk) entity'nin içinde
        await EnsureSlugIsFreeAsync(brand.Slug, exceptId: null, ct);

        db.Brands.Add(brand);
        await db.SaveChangesAsync(ct);
        return ToDto(brand);
    }

    public async Task<BrandDto> UpdateAsync(Guid id, SaveBrandRequest req, CancellationToken ct)
    {
        var brand = await FindAsync(id, ct);
        brand.Rename(req.Name, req.LogoUrl);
        await EnsureSlugIsFreeAsync(brand.Slug, exceptId: id, ct);

        await db.SaveChangesAsync(ct); // EF neyin değiştiğini kendisi biliyor (change tracking), sadece onu UPDATE eder
        return ToDto(brand);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var brand = await FindAsync(id, ct);

        // İş kuralı: içinde ürün olan marka silinemez. DB'deki ON DELETE RESTRICT de aynı şeyi söylüyor,
        // ama burada kontrol edince kullanıcıya anlaşılır bir mesaj verebiliyoruz.
        if (await db.Products.AnyAsync(p => p.BrandId == id, ct))
            throw new DomainException("Bu markaya bağlı ürünler var. Önce ürünleri başka markaya taşıyın.");

        db.Brands.Remove(brand); // AppDbContext.SaveChangesAsync bunu soft delete'e çeviriyor (IsDeleted = true)
        await db.SaveChangesAsync(ct);
    }

    private async Task<Brand> FindAsync(Guid id, CancellationToken ct) =>
        await db.Brands.FirstOrDefaultAsync(b => b.Id == id, ct)
        ?? throw new NotFoundException("Marka bulunamadı.");

    /// <summary>
    /// Aynı slug'a sahip başka marka var mı? "Bioderma" ve "bioderma " aynı slug'ı üretir.
    /// Not: Aynı anda iki istek gelirse ikisi de bu kontrolü geçebilir (race condition).
    /// O durumda DB'deki unique index yakalar, Program.cs onu da 409'a çeviriyor. Çift katman.
    /// </summary>
    private async Task EnsureSlugIsFreeAsync(string slug, Guid? exceptId, CancellationToken ct)
    {
        if (await db.Brands.AnyAsync(b => b.Slug == slug && b.Id != exceptId, ct))
            throw new ConflictException("Bu isimde bir marka zaten var.");
    }

    private static BrandDto ToDto(Brand b) => new(b.Id, b.Name, b.Slug, b.LogoUrl);
}
