namespace Shop.Domain.Enums;

public enum DealerStatus
{
    Pending = 1,   // Başvurdu, belgeleri inceleniyor — fiyatları GÖREMEZ
    Approved = 2,  // Admin onayladı — bayi fiyatlarını görür
    Rejected = 3,
    Suspended = 4
}

public enum OrderStatus
{
    PendingPayment = 1,
    Paid = 2,
    Preparing = 3,
    Shipped = 4,
    Delivered = 5,
    Cancelled = 6,
    Refunded = 7
}

/// <summary>Sipariş kimden geldi: son kullanıcı mı, bayi mi? Fiyat buna göre seçilir.</summary>
public enum CustomerType
{
    Retail = 1,
    Dealer = 2
}
