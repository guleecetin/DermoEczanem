using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Domain.Entities;

namespace Shop.Infrastructure.Persistence.Configurations;

/// <summary>
/// Fluent API: tablo kuralları entity'nin içinde [Attribute] olarak değil burada.
/// Domain temiz kalır, EF'ten habersiz olur.
/// </summary>
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> b)
    {
        b.Property(p => p.Name).HasMaxLength(250).IsRequired();
        b.Property(p => p.Slug).HasMaxLength(280).IsRequired();
        b.Property(p => p.Barcode).HasMaxLength(20).IsRequired();
        b.Property(p => p.RegulatoryNumber).HasMaxLength(100);
        b.Property(p => p.Description).IsRequired();

        // Para: toplam 12 hane, virgülden sonra 2 hane → 9.999.999.999,99 TL'ye kadar
        b.Property(p => p.RetailPrice).HasPrecision(12, 2);
        b.Property(p => p.DealerPrice).HasPrecision(12, 2);

        // Enum'u DB'de sayı değil yazı olarak tut ("Dermocosmetic"): okunabilir, sıra değişince bozulmaz.
        b.Property(p => p.Type).HasConversion<string>().HasMaxLength(30);

        // Postgres'in yerleşik check constraint'i: kod atlansa bile DB 0 TL'yi kabul etmez. Çift katmanlı koruma.
        b.ToTable("products", t =>
        {
            t.HasCheckConstraint("ck_products_price_positive", "\"RetailPrice\" > 0 AND \"DealerPrice\" > 0");
            t.HasCheckConstraint("ck_products_stock_nonnegative", "\"Stock\" >= 0");
        });

        // Tags → Postgres text[] dizisi. GIN index ile "tags @> {'kuru-cilt'}" sorgusu çok hızlı.
        b.Property(p => p.Tags).HasColumnType("text[]");
        b.HasIndex(p => p.Tags).HasMethod("gin");

        // Tekil alanlar. Soft delete'li satırları hariç tut ki silinen ürünün barkodu tekrar kullanılabilsin.
        b.HasIndex(p => p.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        b.HasIndex(p => p.Barcode).IsUnique().HasFilter("\"IsDeleted\" = false");

        // Optimistic concurrency: Postgres'in gizli xmin kolonu. İki kişi aynı anda son ürünü alırsa
        // ikinci SaveChanges DbUpdateConcurrencyException fırlatır → stok eksiye düşmez.
        b.Property<uint>("RowVersion").IsRowVersion();

        b.HasOne(p => p.Brand).WithMany().HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

        // Images private field'da (_images); EF'e ona doğrudan yazmasını söylüyoruz.
        b.HasMany(p => p.Images).WithOne().HasForeignKey(i => i.ProductId);
        b.Navigation(p => p.Images).UsePropertyAccessMode(PropertyAccessMode.Field);

        // Global filter: her sorguya otomatik "WHERE IsDeleted = false" eklenir.
        b.HasQueryFilter(p => !p.IsDeleted);
    }
}

public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> b)
    {
        b.ToTable("product_images");
        b.Property(i => i.Url).HasMaxLength(500).IsRequired();
        b.HasQueryFilter(i => !i.IsDeleted);
    }
}
