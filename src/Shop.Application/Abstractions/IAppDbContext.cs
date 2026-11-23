using Microsoft.EntityFrameworkCore;
using Shop.Domain.Entities;

namespace Shop.Application.Abstractions;

/// <summary>
/// Application katmanı veritabanına bu interface üzerinden erişir.
/// Somut AppDbContext (PostgreSQL, Identity tabloları vs.) Infrastructure'da kalır.
///
/// MÜLAKAT: "Neden Repository pattern kullanmadın?"
/// DbSet zaten bir repository, DbContext zaten bir Unit of Work. Üstüne
/// ProductRepository, BrandRepository yazmak çoğu zaman aynı metotları tekrar yazmak olur.
/// Bu interface ile hem soyutlama hem LINQ'in tüm gücü elimizde.
/// </summary>
public interface IAppDbContext
{
    DbSet<Brand> Brands { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<Dealer> Dealers { get; }
    DbSet<Order> Orders { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
