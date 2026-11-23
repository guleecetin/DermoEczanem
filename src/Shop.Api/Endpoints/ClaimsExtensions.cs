using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Shop.Api.Endpoints;

public static class ClaimsExtensions
{
    /// <summary>
    /// Token'daki "sub" claim'inden kullanıcı ID'si.
    /// GÜVENLİK: Kullanıcı ID'si HİÇBİR ZAMAN istek gövdesinden veya URL'den alınmıyor, hep token'dan.
    /// Yoksa biri "userId": "başkasının-id'si" gönderip başkası adına bayi başvurusu yapabilirdi (IDOR).
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new UnauthorizedAccessException();
}
