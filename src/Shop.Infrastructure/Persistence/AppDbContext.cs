using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Domain.Common;
using Shop.Domain.Entities;
using Shop.Infrastructure.Identity;

namespace Shop.Infrastructure.Persistence;

/// <summary>
/// DbContext yerine IdentityDbContext'ten türüyoruz: kullanıcı, rol, kullanıcı-rol
/// tablolarını (AspNetUsers, AspNetRoles, AspNetUserRoles...) Identity kendisi ekliyor.
/// Generic parametreler: kullanıcı tipi, rol tipi, ID tipi (Guid).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Dealer> Dealers => Set<Dealer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // ÖNCE base: Identity tablolarının ayarları burada yapılıyor. Unutulursa migration hata verir.
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Id'leri biz üretiyoruz (BaseEntity: Guid.CreateVersion7()), veritabanı değil.
        // EF'e bunu açıkça söylemezsek: var olan bir ürünün listesine yeni görsel eklediğimizde
        // EF, Id'si zaten dolu olan görseli "veritabanında var olan kayıt" sanıp INSERT yerine UPDATE üretir.
        // UPDATE 0 satır etkiler → DbUpdateConcurrencyException ("Kayıt başka biri tarafından değiştirildi").
        // ValueGeneratedNever ile EF, değişiklik takibinde bulduğu yeni nesneyi doğru şekilde Added işaretler.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(BaseEntity).IsAssignableFrom(t.ClrType)))
        {
            modelBuilder.Entity(entityType.ClrType).Property(nameof(BaseEntity.Id)).ValueGeneratedNever();
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    break;
                case EntityState.Deleted:
                    entry.State = EntityState.Modified;
                    entry.Entity.IsDeleted = true;
                    entry.Entity.UpdatedAt = now;
                    break;
            }
        }
        return base.SaveChangesAsync(ct);
    }
}