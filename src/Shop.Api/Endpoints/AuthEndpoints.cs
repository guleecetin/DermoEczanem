using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;
using Shop.Application.Abstractions;
using Shop.Application.Auth;
using Shop.Infrastructure.Identity;

namespace Shop.Api.Endpoints;

public static class AuthEndpoints
{
    private const string RefreshCookie = "rt";

    public sealed record RegisterRequest(string FullName, string Email, string Password);
    public sealed record LoginRequest(string Email, string Password);
    public sealed record TwoFactorLoginRequest(string ChallengeToken, string? Code, string? RecoveryCode);
    public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt);
    public sealed record TwoFactorRequiredResponse(bool RequiresTwoFactor, string ChallengeToken);

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapPost("/register", Register);
        group.MapPost("/login", Login);
        group.MapPost("/login/2fa", LoginTwoFactor);
        group.MapPost("/refresh", Refresh);
        group.MapPost("/logout", Logout);
        group.MapGet("/me", Me).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> Register(RegisterRequest req, UserManager<ApplicationUser> users)
    {
        if (string.IsNullOrWhiteSpace(req.FullName))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["fullName"] = ["Ad soyad zorunlu."] });

        var email = req.Email.Trim();
        var user = new ApplicationUser { FullName = req.FullName.Trim(), Email = email, UserName = email };

        var result = await users.CreateAsync(user, req.Password);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
            return Results.ValidationProblem(errors);
        }

        await users.AddToRoleAsync(user, Roles.Customer);
        return Results.Created("/api/auth/me", null);
    }

    /// <summary>
    /// 1. ADIM: Şifre kontrolü.
    /// 2FA kapalıysa → direkt token verilir.
    /// 2FA açıksa   → token VERİLMEZ, 5 dk'lık ara bilet verilir. Kod /login/2fa'ya gönderilir.
    /// </summary>
    private static async Task<IResult> Login(
        LoginRequest req,
        HttpContext http,
        UserManager<ApplicationUser> users,
        ITokenService tokens,
        IRefreshTokenService refreshTokens,
        CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(req.Email.Trim());
        if (user is null) return InvalidCredentials();

        if (await users.IsLockedOutAsync(user)) return LockedOut();

        if (!await users.CheckPasswordAsync(user, req.Password))
        {
            await users.AccessFailedAsync(user); // Hata sayacını 1 artır, 5'e ulaşırsa kilitle
            return await users.IsLockedOutAsync(user) ? LockedOut() : InvalidCredentials();
        }

        if (user.TwoFactorEnabled)
        {
            // DİKKAT: Burada hata sayacını SIFIRLAMIYORUZ.
            // Sıfırlasaydık, şifreyi bilen saldırgan "doğru şifre → 4 yanlış kod → doğru şifre → 4 yanlış kod..."
            // diye sonsuza kadar kod deneyebilirdi. Sayaç ancak 2FA da geçilince sıfırlanıyor.
            return Results.Ok(new TwoFactorRequiredResponse(true, tokens.CreateTwoFactorChallenge(user.Id)));
        }

        await users.ResetAccessFailedCountAsync(user);
        return await IssueSessionAsync(http, user, mfa: false, users, tokens, refreshTokens, ct);
    }

    /// <summary>2. ADIM: Ara bilet + Authenticator kodu (veya kurtarma kodu).</summary>
    private static async Task<IResult> LoginTwoFactor(
        TwoFactorLoginRequest req,
        HttpContext http,
        UserManager<ApplicationUser> users,
        ITokenService tokens,
        IRefreshTokenService refreshTokens,
        CancellationToken ct)
    {
        var userId = await tokens.ValidateTwoFactorChallengeAsync(req.ChallengeToken);
        if (userId is null)
            return Results.Problem("Oturum süresi doldu, tekrar giriş yapın.", statusCode: StatusCodes.Status401Unauthorized);

        var user = await users.FindByIdAsync(userId.Value.ToString());
        if (user is null || !user.TwoFactorEnabled) return Results.Unauthorized();
        if (await users.IsLockedOutAsync(user)) return LockedOut();

        bool valid;
        if (!string.IsNullOrWhiteSpace(req.RecoveryCode))
        {
            // Telefon kaybolursa: tek kullanımlık kurtarma kodu. Kullanılan kod bir daha çalışmaz.
            var redeem = await users.RedeemTwoFactorRecoveryCodeAsync(user, req.RecoveryCode.Trim());
            valid = redeem.Succeeded;
        }
        else
        {
            var code = (req.Code ?? "").Replace(" ", "").Replace("-", "");
            valid = await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code);
        }

        if (!valid)
        {
            // Yanlış kodlar da aynı sayaca yazılıyor: 6 haneli kod brute force ile denenemez.
            await users.AccessFailedAsync(user);
            return await users.IsLockedOutAsync(user)
                ? LockedOut()
                : Results.Problem("Doğrulama kodu hatalı.", statusCode: StatusCodes.Status401Unauthorized);
        }

        await users.ResetAccessFailedCountAsync(user);
        return await IssueSessionAsync(http, user, mfa: true, users, tokens, refreshTokens, ct);
    }

    private static async Task<IResult> Refresh(
        HttpContext http,
        UserManager<ApplicationUser> users,
        ITokenService tokens,
        IRefreshTokenService refreshTokens,
        CancellationToken ct)
    {
        if (!http.Request.Cookies.TryGetValue(RefreshCookie, out var current) || string.IsNullOrEmpty(current))
            return Results.Unauthorized();

        var rotation = await refreshTokens.RotateAsync(current, ct);
        if (rotation is null)
        {
            DeleteRefreshCookie(http);
            return Results.Unauthorized();
        }

        var user = await users.FindByIdAsync(rotation.UserId.ToString());
        if (user is null || await users.IsLockedOutAsync(user))
        {
            await refreshTokens.RevokeAllAsync(rotation.UserId, ct);
            DeleteRefreshCookie(http);
            return Results.Unauthorized();
        }

        var roles = await users.GetRolesAsync(user);

        // 2FA açık kullanıcının refresh token'ı ancak 2FA'dan geçerek alınmış olabilir
        // (2FA açılınca eski oturumların hepsi kapatılıyor, bkz. TwoFactorEndpoints.Enable).
        // Bu yüzden yenilenen token'da da mfa = TwoFactorEnabled.
        var access = tokens.CreateAccessToken(user.Id, user.Email!, roles, mfa: user.TwoFactorEnabled);

        SetRefreshCookie(http, rotation.NewToken, rotation.ExpiresAt);
        return Results.Ok(new AuthResponse(access.Token, access.ExpiresAt));
    }

    private static async Task<IResult> Logout(HttpContext http, IRefreshTokenService refreshTokens, CancellationToken ct)
    {
        if (http.Request.Cookies.TryGetValue(RefreshCookie, out var current) && !string.IsNullOrEmpty(current))
            await refreshTokens.RevokeAsync(current, ct);

        DeleteRefreshCookie(http);
        return Results.NoContent();
    }

    private static async Task<IResult> Me(ClaimsPrincipal principal, UserManager<ApplicationUser> users)
    {
        var user = await CurrentUserAsync(principal, users);
        if (user is null) return Results.Unauthorized();

        var roles = await users.GetRolesAsync(user);
        return Results.Ok(new { user.Id, user.FullName, user.Email, roles, twoFactorEnabled = user.TwoFactorEnabled });
    }

    // ---- Ortak yardımcılar (TwoFactorEndpoints de kullanıyor) ----

    internal static async Task<ApplicationUser?> CurrentUserAsync(ClaimsPrincipal principal, UserManager<ApplicationUser> users)
    {
        var id = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return id is null ? null : await users.FindByIdAsync(id);
    }

    private static async Task<IResult> IssueSessionAsync(
        HttpContext http, ApplicationUser user, bool mfa,
        UserManager<ApplicationUser> users, ITokenService tokens, IRefreshTokenService refreshTokens, CancellationToken ct)
    {
        var roles = await users.GetRolesAsync(user);
        var access = tokens.CreateAccessToken(user.Id, user.Email!, roles, mfa);

        var refresh = await refreshTokens.IssueAsync(user.Id, ct);
        SetRefreshCookie(http, refresh.Token, refresh.ExpiresAt);

        return Results.Ok(new AuthResponse(access.Token, access.ExpiresAt));
    }

    private static IResult InvalidCredentials() =>
        Results.Problem("E-posta veya şifre hatalı.", statusCode: StatusCodes.Status401Unauthorized);

    private static IResult LockedOut() =>
        Results.Problem("Çok fazla hatalı deneme. Lütfen 15 dakika sonra tekrar deneyin.",
            statusCode: StatusCodes.Status429TooManyRequests);

    private static CookieOptions RefreshCookieOptions(DateTime? expires = null) => new()
    {
        HttpOnly = true,                 // JavaScript okuyamaz → XSS ile çalınamaz
        Secure = true,                   // Sadece HTTPS (localhost istisna)
        SameSite = SameSiteMode.Strict,  // Başka sitelerden gelen isteklere eklenmez → CSRF koruması
        Path = "/api/auth",              // Sadece /api/auth/... isteklerinde gönderilir
        Expires = expires,
        IsEssential = true
    };

    private static void SetRefreshCookie(HttpContext http, string token, DateTime expiresAt) =>
        http.Response.Cookies.Append(RefreshCookie, token, RefreshCookieOptions(expiresAt));

    internal static void DeleteRefreshCookie(HttpContext http) =>
        http.Response.Cookies.Delete(RefreshCookie, RefreshCookieOptions());
}
