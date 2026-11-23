namespace Shop.Infrastructure.Identity;

/// <summary>
/// DB'deki her satır bir oturum. Access token'dan farkı: burada durduğu için İPTAL EDİLEBİLİR.
///
/// GÜVENLİK: Token'ın kendisini değil, SHA-256 HASH'ini saklıyoruz.
/// DB sızsa bile saldırgan elindeki hash'le giriş yapamaz (şifrelerle aynı mantık).
/// </summary>
public class RefreshToken
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UserId { get; private set; }
    public string TokenHash { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }

    public DateTime? RevokedAt { get; private set; }          // Doluysa iptal edilmiş
    public string? ReplacedByTokenHash { get; private set; }  // Rotation'da yerine hangisi geldi

    private RefreshToken() { }

    public RefreshToken(Guid userId, string tokenHash, DateTime createdAt, DateTime expiresAt)
    {
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public bool IsRevoked => RevokedAt is not null;
    public bool IsExpired(DateTime now) => ExpiresAt <= now;

    public void Revoke(DateTime now, string? replacedByHash = null)
    {
        RevokedAt = now;
        ReplacedByTokenHash = replacedByHash;
    }
}
