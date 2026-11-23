using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Domain.Entities;

namespace Shop.Infrastructure.Persistence.Configurations;

public class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> b)
    {
        b.ToTable("brands");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(120).IsRequired();
        b.Property(x => x.LogoUrl).HasMaxLength(500);
        b.HasIndex(x => x.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        b.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> b)
    {
        b.ToTable("categories");
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Slug).HasMaxLength(120).IsRequired();

        // Kendine referans: Parent ↔ Children
        b.HasOne(x => x.Parent)
         .WithMany(x => x.Children)
         .HasForeignKey(x => x.ParentId)
         .OnDelete(DeleteBehavior.Restrict); // Altında kategori varken üst kategori silinemez

        b.Navigation(x => x.Children).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => x.Slug).IsUnique().HasFilter("\"IsDeleted\" = false");
        b.HasQueryFilter(x => !x.IsDeleted);
    }
}
