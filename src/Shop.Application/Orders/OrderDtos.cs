using Shop.Domain.Enums;

namespace Shop.Application.Orders;

// ---- Sepet ----
// Sepet TARAYICIDA tutuluyor (frontend'de). Sunucuya sadece "hangi ürün, kaç adet" gelir.
// FİYAT ASLA istekte yok: sunucu her seferinde veritabanından okuyup kendisi hesaplar.
public sealed record CartItemRequest(Guid ProductId, int Quantity);
public sealed record CartQuoteRequest(List<CartItemRequest>? Items);

public sealed record CartLine(
    Guid ProductId,
    string Name,
    string Slug,
    string? ImageUrl,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    bool Available,
    string? Problem);

public sealed record CartQuote(
    IReadOnlyList<CartLine> Lines,
    decimal SubTotal,
    decimal ShippingCost,
    decimal Total,
    bool CanCheckout);

// ---- Sipariş ----
public sealed record PlaceOrderRequest(
    List<CartItemRequest>? Items,
    string FullName,
    string Phone,
    string Address,
    string City);

public sealed record OrderItemDto(Guid ProductId, string ProductName, string Barcode, decimal UnitPrice, int Quantity, decimal LineTotal);

public sealed record OrderDto(
    string OrderNumber,
    OrderStatus Status,
    CustomerType CustomerType,
    IReadOnlyList<OrderItemDto> Items,
    decimal SubTotal,
    decimal ShippingCost,
    decimal Total,
    string ShippingFullName,
    string ShippingPhone,
    string ShippingAddress,
    string ShippingCity,
    string? TrackingNumber,
    DateTime CreatedAt);

public sealed record OrderSummary(
    string OrderNumber,
    OrderStatus Status,
    CustomerType CustomerType,
    string CustomerName,
    int ItemCount,
    decimal Total,
    DateTime CreatedAt);

// ---- Admin işlemleri ----
public sealed record MarkPaidRequest(string PaymentReference);
public sealed record ShipRequest(string TrackingNumber);
