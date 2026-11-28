using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Catalog;
using Shop.Application.Common;
using Shop.Domain.Common;
using Shop.Domain.Entities;
using Shop.Domain.Enums;

namespace Shop.Application.Orders;

public sealed class OrderService(IAppDbContext db)
{
    private const int MaxLines = 50;                     // Bir sepette en fazla 50 farklı ürün
    private const int MaxRetailQuantityPerProduct = 20;  // Müşteri bir üründen en fazla 20 adet (stok toplayan karaborsacıya karşı)
    private const int MaxQuantityPerProduct = 1000;      // Bayi dahil üst sınır

    // =====================================================================
    //  SEPET ÖZETİ: "Sepetimdeki ürünler şu an kaça, stokta var mı?"
    //  Hiçbir şey kaydetmez, stok ayırmaz. Sadece hesaplar.
    // =====================================================================
    public async Task<CartQuote> QuoteAsync(CartQuoteRequest req, PriceView view, CancellationToken ct)
    {
        var wanted = Normalize(req.Items);
        var ids = wanted.Keys.ToList();
        var isDealer = view == PriceView.Dealer;

        var products = await db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new
            {
                p.Id, p.Name, p.Slug, p.IsActive, p.Stock, p.RetailPrice, p.DealerPrice, p.MinDealerQuantity,
                ImageUrl = p.Images.OrderBy(i => i.SortOrder).Select(i => i.Url).FirstOrDefault()
            })
            .ToDictionaryAsync(p => p.Id, ct);

        var lines = new List<CartLine>();
        foreach (var (id, qty) in wanted)
        {
            if (!products.TryGetValue(id, out var p) || !p.IsActive)
            {
                lines.Add(new CartLine(id, "Ürün bulunamadı", "", null, 0, qty, 0, false, "Bu ürün artık satışta değil."));
                continue;
            }

            var price = isDealer ? p.DealerPrice : p.RetailPrice;

            // Kesin stok adedini söylemiyoruz ("stokta 3 tane var" demiyoruz), sadece yetmediğini söylüyoruz.
            string? problem =
                p.Stock == 0 ? "Stokta yok." :
                p.Stock < qty ? "İstediğiniz adette stok yok, adedi azaltın." :
                isDealer && qty < p.MinDealerQuantity ? $"Bayi siparişinde bu üründen en az {p.MinDealerQuantity} adet alınmalı." :
                !isDealer && qty > MaxRetailQuantityPerProduct ? $"Bir üründen en fazla {MaxRetailQuantityPerProduct} adet alınabilir." :
                null;

            lines.Add(new CartLine(p.Id, p.Name, p.Slug, p.ImageUrl, price, qty, price * qty, problem is null, problem));
        }

        var subTotal = lines.Where(l => l.Available).Sum(l => l.LineTotal);
        var shipping = ShippingPolicy.Calculate(isDealer ? CustomerType.Dealer : CustomerType.Retail, subTotal);

        return new CartQuote(lines, subTotal, shipping, subTotal + shipping, CanCheckout: lines.All(l => l.Available));
    }

    // =====================================================================
    //  SİPARİŞ VER
    // =====================================================================
    public async Task<(OrderDto Order, bool Created)> PlaceAsync(
        Guid userId, PriceView view, string idempotencyKey, PlaceOrderRequest req, CancellationToken ct)
    {
        idempotencyKey = (idempotencyKey ?? "").Trim();
        if (idempotencyKey.Length is < 8 or > 100)
            throw new DomainException("Idempotency-Key header'ı zorunlu (8-100 karakter).");

        // 1) IDEMPOTENCY: Bu anahtarla daha önce sipariş açıldıysa YENİSİNİ AÇMA, onu döndür.
        var existing = await OrdersWithItems()
            .FirstOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null) return (ToDto(existing), Created: false);

        var wanted = Normalize(req.Items);
        var customerType = view == PriceView.Dealer ? CustomerType.Dealer : CustomerType.Retail;

        if (customerType == CustomerType.Retail && wanted.Values.Any(q => q > MaxRetailQuantityPerProduct))
            throw new DomainException($"Bir üründen en fazla {MaxRetailQuantityPerProduct} adet alınabilir.");

        // 2) Ürünleri TAKİP EDEREK yükle (AsNoTracking YOK): stoklarını değiştireceğiz.
        var ids = wanted.Keys.ToList();
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);

        // 3) Siparişi kur. Fiyat ve stok kuralları Order.AddItem'ın içinde:
        //    fiyat ürünün kendisinden okunur, stok düşülür, bayi minimum adedi kontrol edilir.
        var order = new Order(userId, customerType, req.FullName, req.Phone, req.Address, req.City, idempotencyKey);
        foreach (var (id, qty) in wanted)
        {
            if (!products.TryGetValue(id, out var product))
                throw new DomainException("Sepetinizdeki bir ürün artık satışta değil. Sepetinizi güncelleyin.");
            order.AddItem(product, qty);
        }
        order.SetShippingCost(ShippingPolicy.Calculate(customerType, order.SubTotal));

        db.Orders.Add(order);

        // 4) TRANSACTION: SaveChangesAsync, siparişi + sipariş kalemlerini + bütün ürünlerin stok düşüşünü
        //    TEK BİR veritabanı işleminde kaydeder. Biri başarısız olursa HİÇBİRİ kaydedilmez.
        //    "Sipariş oluştu ama stok düşmedi" ya da "stok düştü ama sipariş yok" durumu oluşamaz.
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Aynı anda başkası aynı ürünü aldı ve stok değişti (Gün 1'deki xmin kontrolü).
            throw new ConflictException("Sepetinizdeki bir ürünün stoğu az önce değişti. Lütfen sepetinizi kontrol edip tekrar deneyin.");
        }

        return (ToDto(order), Created: true);
    }

    // =====================================================================
    //  MÜŞTERİ: siparişlerim
    // =====================================================================
    public Task<PagedResult<OrderSummary>> ListMineAsync(Guid userId, int? page, int? pageSize, CancellationToken ct) =>
        ListAsync(db.Orders.Where(o => o.UserId == userId), page, pageSize, ct);

    public async Task<OrderDto> GetMineAsync(Guid userId, string orderNumber, CancellationToken ct)
    {
        // GÜVENLİK: Başkasının siparişi istenirse 403 değil 404 dönüyoruz.
        // 403 deseydik "bu numarada bir sipariş VAR ama senin değil" bilgisini vermiş olurduk.
        var order = await OrdersWithItems()
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber && o.UserId == userId, ct)
            ?? throw new NotFoundException("Sipariş bulunamadı.");
        return ToDto(order);
    }

    /// <summary>Müşteri sadece ÖDENMEMİŞ siparişini iptal edebilir. Ödenmişse iade süreci gerekir.</summary>
    public async Task<OrderDto> CancelMineAsync(Guid userId, string orderNumber, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber && o.UserId == userId, ct)
            ?? throw new NotFoundException("Sipariş bulunamadı.");

        if (order.Status != OrderStatus.PendingPayment)
            throw new DomainException("Ödemesi alınmış siparişi iptal etmek için bizimle iletişime geçin.");

        await CancelAndRestoreStockAsync(order, ct);
        return ToDto(order);
    }

    // =====================================================================
    //  ADMIN
    // =====================================================================
    public Task<PagedResult<OrderSummary>> ListAllAsync(OrderStatus? status, int? page, int? pageSize, CancellationToken ct)
    {
        var query = db.Orders.AsQueryable();
        if (status is not null) query = query.Where(o => o.Status == status);
        return ListAsync(query, page, pageSize, ct);
    }

    public async Task<OrderDto> GetAsync(string orderNumber, CancellationToken ct) =>
        ToDto(await OrdersWithItems().FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct)
              ?? throw new NotFoundException("Sipariş bulunamadı."));

    // Ödeme entegrasyonu (iyzico/PayTR) gelene kadar: havale/EFT gelince admin elle "ödendi" işaretler.
    public Task<OrderDto> MarkPaidAsync(string orderNumber, string paymentReference, CancellationToken ct) =>
        ChangeAsync(orderNumber, o => o.MarkPaid(Required(paymentReference, "Ödeme referansı")), ct);

    public Task<OrderDto> MarkPreparingAsync(string orderNumber, CancellationToken ct) =>
        ChangeAsync(orderNumber, o => o.MarkPreparing(), ct);

    public Task<OrderDto> ShipAsync(string orderNumber, string trackingNumber, CancellationToken ct) =>
        ChangeAsync(orderNumber, o => o.Ship(Required(trackingNumber, "Kargo takip numarası")), ct);

    public Task<OrderDto> MarkDeliveredAsync(string orderNumber, CancellationToken ct) =>
        ChangeAsync(orderNumber, o => o.MarkDelivered(), ct);

    public async Task<OrderDto> CancelAsync(string orderNumber, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct)
                    ?? throw new NotFoundException("Sipariş bulunamadı.");
        await CancelAndRestoreStockAsync(order, ct);
        return ToDto(order);
    }

    // =====================================================================
    //  ARKA PLAN İŞİ: ödeme süresi dolan siparişler (ExpireUnpaidOrdersJob çağırır)
    // =====================================================================

    /// <summary>Süresi dolmuş, hâlâ ödeme bekleyen siparişlerin numaraları. En eskiden başlayarak, en fazla max adet.</summary>
    public Task<List<string>> FindExpiredUnpaidAsync(DateTime cutoff, int max, CancellationToken ct) =>
        db.Orders.AsNoTracking()
            .Where(o => o.Status == OrderStatus.PendingPayment && o.CreatedAt < cutoff) // (Status, CreatedAt) index'ini kullanır
            .OrderBy(o => o.CreatedAt)
            .Select(o => o.OrderNumber)
            .Take(max)
            .ToListAsync(ct);

    /// <summary>
    /// Tek bir siparişi süresi dolduğu için iptal eder ve stoğu iade eder.
    /// Listeyi aldığımız an ile bu satır arasında admin "ödendi" işaretlemiş olabilir:
    /// bu yüzden siparişi TEKRAR okuyup durumunu yeniden kontrol ediyoruz.
    /// Tam aynı milisaniyede değiştiyse xmin (RowVersion) yakalar → DbUpdateConcurrencyException.
    /// </summary>
    public async Task<bool> ExpireAsync(string orderNumber, DateTime cutoff, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct);
        if (order is null || order.Status != OrderStatus.PendingPayment || order.CreatedAt >= cutoff)
            return false;

        await CancelAndRestoreStockAsync(order, ct);
        return true;
    }

    // =====================================================================
    //  Yardımcılar
    // =====================================================================
    private IQueryable<Order> OrdersWithItems() => db.Orders.AsNoTracking().Include(o => o.Items);

    private async Task<OrderDto> ChangeAsync(string orderNumber, Action<Order> change, CancellationToken ct)
    {
        var order = await db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.OrderNumber == orderNumber, ct)
                    ?? throw new NotFoundException("Sipariş bulunamadı.");
        change(order); // Durum makinesi Order entity'sinde: izinsiz geçiş DomainException → 400
        await db.SaveChangesAsync(ct);
        return ToDto(order);
    }

    /// <summary>İptal + stok iadesi aynı SaveChanges'ta: ikisi birlikte kaydedilir ya da hiçbiri.</summary>
    private async Task CancelAndRestoreStockAsync(Order order, CancellationToken ct)
    {
        order.Cancel(); // Kargoya verilmişse DomainException

        var ids = order.Items.Select(i => i.ProductId).ToList();
        // IgnoreQueryFilters: ürün bu arada silinmiş (soft delete) olsa bile stoğunu geri ekle.
        var products = await db.Products.IgnoreQueryFilters().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        foreach (var item in order.Items)
            if (products.TryGetValue(item.ProductId, out var product))
                product.IncreaseStock(item.Quantity);

        await db.SaveChangesAsync(ct);
    }

    private static async Task<PagedResult<OrderSummary>> ListAsync(IQueryable<Order> query, int? page, int? pageSize, CancellationToken ct)
    {
        var (p, size) = Paging.Normalize(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id)
            .Skip((p - 1) * size).Take(size)
            .Select(o => new OrderSummary(
                o.OrderNumber, o.Status, o.CustomerType, o.ShippingFullName,
                o.Items.Count(),
                o.SubTotal + o.ShippingCost, // Total C# property'si SQL'e çevrilemez, toplamı SQL'de yapıyoruz
                o.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<OrderSummary>(items, p, size, total);
    }

    /// <summary>Aynı ürün sepete iki satır olarak gelirse birleştir, adetleri kontrol et.</summary>
    private static Dictionary<Guid, int> Normalize(List<CartItemRequest>? items)
    {
        if (items is null || items.Count == 0) throw new DomainException("Sepet boş.");
        if (items.Count > MaxLines) throw new DomainException($"Sepette en fazla {MaxLines} farklı ürün olabilir.");

        var merged = new Dictionary<Guid, int>();
        foreach (var item in items)
        {
            if (item.Quantity <= 0) throw new DomainException("Adet en az 1 olmalı.");
            if (item.Quantity > MaxQuantityPerProduct) throw new DomainException($"Bir üründen en fazla {MaxQuantityPerProduct} adet.");
            merged[item.ProductId] = merged.GetValueOrDefault(item.ProductId) + item.Quantity;
        }

        if (merged.Values.Any(q => q > MaxQuantityPerProduct))
            throw new DomainException($"Bir üründen en fazla {MaxQuantityPerProduct} adet.");
        return merged;
    }

    private static string Required(string? value, string field)
    {
        var v = (value ?? "").Trim();
        if (v.Length is 0 or > 100) throw new DomainException($"{field} zorunludur (en fazla 100 karakter).");
        return v;
    }

    private static OrderDto ToDto(Order o) => new(
        o.OrderNumber, o.Status, o.CustomerType,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductName, i.Barcode, i.UnitPrice, i.Quantity, i.LineTotal)).ToList(),
        o.SubTotal, o.ShippingCost, o.Total,
        o.ShippingFullName, o.ShippingPhone, o.ShippingAddress, o.ShippingCity,
        o.TrackingNumber, o.CreatedAt);
}
