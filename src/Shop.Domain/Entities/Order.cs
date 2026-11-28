using Shop.Domain.Common;
using Shop.Domain.Enums;

namespace Shop.Domain.Entities;

/// <summary>
/// Sipariş "aggregate root": OrderItem'lar sadece Order üzerinden eklenir,
/// toplam tutar her zaman tutarlı kalır.
/// </summary>
public class Order : BaseEntity
{
    public string OrderNumber { get; private set; } = null!; // Müşteriye gösterilen: "SP-20261106-4F2A"
    public Guid UserId { get; private set; }
    public CustomerType CustomerType { get; private set; }
    public OrderStatus Status { get; private set; } = OrderStatus.PendingPayment;

    // Adres snapshot: müşteri sonra adresini değiştirse de faturadaki adres değişmemeli.
    public string ShippingFullName { get; private set; } = null!;
    public string ShippingPhone { get; private set; } = null!;
    public string ShippingAddress { get; private set; } = null!;
    public string ShippingCity { get; private set; } = null!;

    public decimal SubTotal { get; private set; }
    public decimal ShippingCost { get; private set; }
    public decimal Total => SubTotal + ShippingCost;

    public string? PaymentProviderRef { get; private set; } // iyzico/PayTR işlem no. Kart bilgisi ASLA burada değil.

    /// <summary>
    /// IDEMPOTENCY: Frontend her "Sipariş ver" denemesi için tek bir anahtar üretir.
    /// Aynı anahtarla ikinci istek gelirse (çift tıklama, ağ kopup tekrar deneme) yeni sipariş AÇILMAZ,
    /// ilk sipariş geri döner. (UserId + IdempotencyKey) veritabanında tekil.
    /// </summary>
    public string? IdempotencyKey { get; private set; }
    public string? TrackingNumber { get; private set; }

    private readonly List<OrderItem> _items = [];
    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    private Order() { }

    public Order(Guid userId, CustomerType customerType,
        string fullName, string phone, string address, string city, string? idempotencyKey = null)
    {
        UserId = userId;
        CustomerType = customerType;
        ShippingFullName = Required(fullName, "Ad soyad", 150);
        ShippingPhone = Required(phone, "Telefon", 20);
        ShippingAddress = Required(address, "Adres", 500);
        ShippingCity = Required(city, "Şehir", 50);
        IdempotencyKey = idempotencyKey;
        OrderNumber = $"SP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
    }

    /// <summary>
    /// GÜVENLİK: Fiyat parametre olarak dışarıdan ALINMIYOR. Product'tan okunuyor.
    /// Frontend'den "fiyat: 1 TL" gönderen biri hiçbir şey kazanamaz.
    /// </summary>
    public void AddItem(Product product, int quantity)
    {
        if (Status != OrderStatus.PendingPayment) throw new DomainException("Ödenmiş siparişe ürün eklenemez.");
        if (!product.IsActive) throw new DomainException($"{product.Name} satışta değil.");
        if (CustomerType == CustomerType.Dealer && quantity < product.MinDealerQuantity)
            throw new DomainException($"{product.Name} için bayi minimum adedi {product.MinDealerQuantity}.");

        product.DecreaseStock(quantity);
        _items.Add(new OrderItem(Id, product, quantity, product.PriceFor(CustomerType)));
        SubTotal = _items.Sum(i => i.LineTotal);
    }

    public void SetShippingCost(decimal cost)
    {
        if (cost < 0) throw new DomainException("Kargo ücreti negatif olamaz.");
        ShippingCost = cost;
    }

    public void MarkPaid(string paymentRef)
    {
        if (Status != OrderStatus.PendingPayment) throw new DomainException("Sipariş ödeme beklemiyor.");
        Status = OrderStatus.Paid;
        PaymentProviderRef = paymentRef;
    }

    public void MarkPreparing() => Transition(OrderStatus.Paid, OrderStatus.Preparing);

    public void Ship(string trackingNumber)
    {
        Transition(OrderStatus.Preparing, OrderStatus.Shipped);
        TrackingNumber = trackingNumber;
    }

    public void MarkDelivered() => Transition(OrderStatus.Shipped, OrderStatus.Delivered);

    /// <summary>
    /// BEYAZ LİSTE: Sadece bu üç durumda iptal edilebilir.
    /// Eskiden "Shipped veya Delivered ise yasak" diyorduk (kara liste) ve Cancelled'ı unutmuştuk:
    /// iptal edilmiş siparişe tekrar tekrar iptal isteği gelince her seferinde stok iade ediliyordu.
    /// Beyaz listede ileride yeni bir durum eklenirse o durum OTOMATİK olarak yasak olur.
    /// </summary>
    public void Cancel()
    {
        if (Status is OrderStatus.Shipped or OrderStatus.Delivered)
            throw new DomainException("Kargoya verilmiş sipariş iptal edilemez, iade süreci başlatılmalı.");
        if (Status is not (OrderStatus.PendingPayment or OrderStatus.Paid or OrderStatus.Preparing))
            throw new DomainException("Bu sipariş zaten iptal edilmiş veya iade edilmiş.");
        Status = OrderStatus.Cancelled;
    }

    private static string Required(string? value, string field, int max)
    {
        var v = (value ?? "").Trim();
        if (v.Length == 0) throw new DomainException($"{field} zorunludur.");
        if (v.Length > max) throw new DomainException($"{field} en fazla {max} karakter olabilir.");
        return v;
    }

    // Durum makinesi: sadece izin verilen geçişler. "Teslim edildi"den "Hazırlanıyor"a dönülemez.
    private void Transition(OrderStatus from, OrderStatus to)
    {
        if (Status != from) throw new DomainException($"Sipariş {Status} durumundan {to} durumuna geçemez.");
        Status = to;
    }
}

/// <summary>Ürün adı ve fiyatı snapshot: ürün sonra zamlanırsa eski sipariş değişmez.</summary>
public class OrderItem : BaseEntity
{
    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } = null!;
    public string Barcode { get; private set; } = null!;
    public decimal UnitPrice { get; private set; }
    public int Quantity { get; private set; }
    public decimal LineTotal => UnitPrice * Quantity;

    private OrderItem() { }
    internal OrderItem(Guid orderId, Product product, int quantity, decimal unitPrice)
    {
        OrderId = orderId;
        ProductId = product.Id;
        ProductName = product.Name;
        Barcode = product.Barcode;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }
}
