namespace Shop.Application.Abstractions;

public interface IRefreshTokenService
{
    /// <summary>Login'de yeni refresh token üretir ve DB'ye kaydeder.</summary>
    Task<IssuedRefreshToken> IssueAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// ROTATION: Eski token'ı iptal eder, yerine yenisini verir.
    /// Token geçersizse null döner.
    /// </summary>
    Task<RefreshRotation?> RotateAsync(string token, CancellationToken ct);

    /// <summary>Logout: tek bir token'ı iptal eder.</summary>
    Task RevokeAsync(string token, CancellationToken ct);

    /// <summary>Kullanıcının bütün oturumlarını kapatır (ör. admin engelledi, token çalındı).</summary>
    Task RevokeAllAsync(Guid userId, CancellationToken ct);
}

public sealed record IssuedRefreshToken(string Token, DateTime ExpiresAt);
public sealed record RefreshRotation(Guid UserId, string NewToken, DateTime ExpiresAt);
