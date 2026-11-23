using Shop.Domain.Enums;

namespace Shop.Application.Orders;

/// <summary>
/// Kargo ücreti kuralı tek yerde. Hem sepet özeti hem sipariş aynı kuralı kullanıyor;
/// iki yerde ayrı ayrı yazsaydık biri değişip diğeri unutulunca müşteri sepette başka, siparişte başka tutar görürdü.
/// NOT: Rakamlar örnek. Abinin belirleyeceği gerçek değerler ileride admin ayarlarına taşınacak.
/// </summary>
public static class ShippingPolicy
{
    public const decimal RetailFreeShippingThreshold = 750m;
    public const decimal RetailShippingCost = 59.90m;

    public const decimal DealerFreeShippingThreshold = 5000m;
    public const decimal DealerShippingCost = 150m;

    public static decimal Calculate(CustomerType customerType, decimal subTotal)
    {
        if (subTotal <= 0) return 0;

        return customerType == CustomerType.Dealer
            ? subTotal >= DealerFreeShippingThreshold ? 0 : DealerShippingCost
            : subTotal >= RetailFreeShippingThreshold ? 0 : RetailShippingCost;
    }
}
