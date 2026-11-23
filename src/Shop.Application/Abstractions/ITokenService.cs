namespace Shop.Application.Abstractions;

/// <summary>
/// DEPENDENCY INVERSION örneği:
/// Application katmanı "bana token üreten bir şey lazım" der, nasıl üretildiğini bilmez.
/// Somut sınıf (JwtTokenService) Infrastructure'da.
/// </summary>
public interface ITokenService
{
    /// <param name="mfa">Kullanıcı 2FA kodunu girerek mi giriş yaptı? Token'a "amr: mfa" claim'i eklenir.</param>
    AccessToken CreateAccessToken(Guid userId, string email, IEnumerable<string> roles, bool mfa);

    /// <summary>
    /// Şifre doğru ama 2FA kodu henüz girilmedi: 5 dakikalık "ara bilet" üretir.
    /// Bu token ile API'ye istek ATILAMAZ, sadece 2FA kodunu göndermeye yarar.
    /// </summary>
    string CreateTwoFactorChallenge(Guid userId);

    /// <summary>Ara bilet geçerliyse kullanıcı ID'sini döner, değilse null.</summary>
    Task<Guid?> ValidateTwoFactorChallengeAsync(string challengeToken);
}

public sealed record AccessToken(string Token, DateTime ExpiresAt);
