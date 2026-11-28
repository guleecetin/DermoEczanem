using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Domain.Entities;

namespace Shop.Infrastructure.Persistence.Configurations;

public class DealerConfiguration : IEntityTypeConfiguration<Dealer>
{
    public void Configure(EntityTypeBuilder<Dealer> b)
    {
        b.ToTable("dealers");
        b.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
        b.Property(x => x.TaxNumber).HasMaxLength(11).IsRequired();
        b.Property(x => x.TaxOffice).HasMaxLength(100).IsRequired();
        b.Property(x => x.Phone).HasMaxLength(20).IsRequired();
        b.Property(x => x.Address).HasMaxLength(500).IsRequired();
        b.Property(x => x.DocumentUrl).HasMaxLength(500);
        b.Property(x => x.RejectionReason).HasMaxLength(500);
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        b.HasIndex(x => x.TaxNumber).IsUnique();
        b.HasIndex(x => x.UserId).IsUnique(); // Bir kullanıcı = bir bayi

        // İki admin aynı anda biri "onayla" diğeri "reddet" derse ikincisi 409 alır.
        b.Property<uint>("RowVersion").IsRowVersion();
        b.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> b)
    {
        b.ToTable("orders");
        b.Property(x => x.OrderNumber).HasMaxLength(30).IsRequired();
        b.HasIndex(x => x.OrderNumber).IsUnique();
        b.HasIndex(x => x.UserId); // "Siparişlerim" sayfası bu kolona göre sorgular
        // Arka plan işi her dakika "ödeme bekleyen VE 30 dk'dan eski" siparişleri arıyor.
        // Index olmasa her seferinde bütün orders tablosu taranırdı (full table scan).
        b.HasIndex(x => new { x.Status, x.CreatedAt });

        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.CustomerType).HasConversion<string>().HasMaxLength(10);
        b.Property(x => x.SubTotal).HasPrecision(12, 2);
        b.Property(x => x.ShippingCost).HasPrecision(12, 2);

        b.Property(x => x.ShippingFullName).HasMaxLength(150).IsRequired();
        b.Property(x => x.ShippingPhone).HasMaxLength(20).IsRequired();
        b.Property(x => x.ShippingAddress).HasMaxLength(500).IsRequired();
        b.Property(x => x.ShippingCity).HasMaxLength(50).IsRequired();
        b.Property(x => x.PaymentProviderRef).HasMaxLength(100);

        // Aynı kullanıcı aynı anahtarla İKİ sipariş açamaz. Kod kontrolünü aynı anda iki istek geçse bile DB durdurur.
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        b.HasIndex(x => new { x.UserId, x.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
        b.Property(x => x.TrackingNumber).HasMaxLength(50);

        // Optimistic concurrency (Postgres xmin). İki istek siparişi AYNI ANDA okuyup biri "kargoya ver",
        // diğeri "iptal et" derse: ikinci SaveChanges 0 satır günceller → DbUpdateConcurrencyException → 409.
        b.Property<uint>("RowVersion").IsRowVersion();

        b.HasMany(x => x.Items).WithOne().HasForeignKey(i => i.OrderId);
        b.Navigation(x => x.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> b)
    {
        b.ToTable("order_items");
        b.Property(x => x.ProductName).HasMaxLength(250).IsRequired();
        b.Property(x => x.Barcode).HasMaxLength(20).IsRequired();
        b.Property(x => x.UnitPrice).HasPrecision(12, 2);
        b.HasQueryFilter(x => !x.IsDeleted);
    }
}
