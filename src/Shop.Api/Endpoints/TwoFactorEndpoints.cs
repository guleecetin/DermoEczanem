using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Shop.Application.Abstractions;
using Shop.Infrastructure.Identity;

namespace Shop.Api.Endpoints;

/// <summary>
/// 2FA KURULUMU. İki adım:
///   1) /setup  → Sunucu gizli anahtar üretir, telefona eklenmek üzere döner.
///   2) /enable → Kullanıcı telefondaki ilk kodu girer. Kod tutarsa 2FA açılır.
/// Neden iki adım? Kullanıcı anahtarı telefona yanlış eklediyse 2FA'yı açar ve hesabına giremez.
/// İkinci adım "telefon doğru kod üretiyor mu" testidir.
/// </summary>
public static class TwoFactorEndpoints
{
    private const string Issuer = "Shop"; // Authenticator uygulamasında görünen isim

    public sealed record EnableRequest(string Code);

    public static IEndpointRouteBuilder MapTwoFactorEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth/2fa").RequireAuthorization();
        group.MapPost("/setup", Setup);
        group.MapPost("/enable", Enable);
        return app;
    }

    private static async Task<IResult> Setup(ClaimsPrincipal principal, UserManager<ApplicationUser> users)
    {
        var user = await AuthEndpoints.CurrentUserAsync(principal, users);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled)
            return Results.Problem("2FA zaten açık.", statusCode: StatusCodes.Status400BadRequest);

        // Her kurulumda yeni anahtar üret (yarım kalmış eski bir kurulumun anahtarı kullanılmasın).
        await users.ResetAuthenticatorKeyAsync(user);
        var key = await users.GetAuthenticatorKeyAsync(user)
                  ?? throw new InvalidOperationException("Authenticator anahtarı üretilemedi.");

        // otpauth:// adresi, QR kodun içindeki metin. Frontend'de bunu QR koda çevireceğiz.
        // Şimdilik test için "sharedKey"i Authenticator uygulamasına elle gireceğiz.
        var uri = $"otpauth://totp/{Uri.EscapeDataString(Issuer)}:{Uri.EscapeDataString(user.Email!)}" +
                  $"?secret={key}&issuer={Uri.EscapeDataString(Issuer)}&digits=6";

        return Results.Ok(new { sharedKey = key, authenticatorUri = uri });
    }

    private static async Task<IResult> Enable(
        EnableRequest req,
        HttpContext http,
        ClaimsPrincipal principal,
        UserManager<ApplicationUser> users,
        IRefreshTokenService refreshTokens,
        CancellationToken ct)
    {
        var user = await AuthEndpoints.CurrentUserAsync(principal, users);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled)
            return Results.Problem("2FA zaten açık.", statusCode: StatusCodes.Status400BadRequest);

        var code = req.Code.Replace(" ", "").Replace("-", "");
        var valid = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code);
        if (!valid)
            return Results.Problem("Kod hatalı. Telefondaki güncel kodu girin.", statusCode: StatusCodes.Status400BadRequest);

        await users.SetTwoFactorEnabledAsync(user, true);

        // Telefon kaybolursa diye 10 adet tek kullanımlık kurtarma kodu. SADECE BİR KEZ gösterilir.
        var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);

        // GÜVENLİK: 2FA açılmadan önce alınmış bütün oturumları kapat.
        // Yoksa şifreyi çalmış biri, 2FA açılmadan önce aldığı refresh token ile girmeye devam ederdi.
        await refreshTokens.RevokeAllAsync(user.Id, ct);
        AuthEndpoints.DeleteRefreshCookie(http);

        return Results.Ok(new
        {
            message = "2FA açıldı. Kurtarma kodlarını güvenli bir yere kaydet, sonra tekrar giriş yap.",
            recoveryCodes
        });
    }
}
