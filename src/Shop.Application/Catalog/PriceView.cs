using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Shop.Application.Abstractions;
using Shop.Application.Auth;
using Shop.Domain.Enums;

namespace Shop.Application.Catalog;

/// <summary>Ürünü kim görüyor? Hangi alanların gösterileceği buna göre belirleniyor.</summary>
public enum PriceView
{
    Retail, // Ziyaretçi veya müşteri: sadece perakende fiyat
    Dealer, // ONAYLI bayi: bayi fiyatı ve minimum adet de görünür
    Admin   // Her şey: stok adedi, pasif ürünler
}

public sealed class PriceViewResolver(IAppDbContext db)
{
    /// <summary>
    /// Token'da "role: Dealer" olması YETMEZ, bayinin şu an onaylı olduğunu DB'den kontrol ediyoruz.
    /// Neden? Admin bir bayiyi askıya alırsa, bayinin elindeki token 15 dk daha geçerli.
    /// Rol token'da yazıyor ama durum DB'de; DB'ye bakınca askıya alınan bayi anında bayi fiyatını kaybeder.
    /// </summary>
    public async Task<PriceView> ResolveAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        if (user.Identity?.IsAuthenticated != true) return PriceView.Retail;
        if (!user.IsInRole(Roles.Dealer)) return PriceView.Retail;
        if (!Guid.TryParse(user.FindFirst("sub")?.Value, out var userId)) return PriceView.Retail;

        var approved = await db.Dealers.AnyAsync(d => d.UserId == userId && d.Status == DealerStatus.Approved, ct);
        return approved ? PriceView.Dealer : PriceView.Retail;
    }
}
