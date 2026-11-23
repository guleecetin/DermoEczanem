using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shop.Application.Abstractions;
using Shop.Infrastructure.Identity;
using Shop.Infrastructure.Persistence;

namespace Shop.Infrastructure.Auth;

public sealed class RefreshTokenService(AppDbContext db, IOptions<JwtOptions> options, TimeProvider time)
    : IRefreshTokenService
{
    public async Task<IssuedRefreshToken> IssueAsync(Guid userId, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var (token, hash) = Generate();
        var expiresAt = now.AddDays(options.Value.RefreshTokenDays);

        db.RefreshTokens.Add(new RefreshToken(userId, hash, now, expiresAt));
        await db.SaveChangesAsync(ct);

        return new IssuedRefreshToken(token, expiresAt);
    }

    public async Task<RefreshRotation?> RotateAsync(string token, CancellationToken ct)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var hash = Hash(token);
        var existing = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (existing is null) return null;

        // REUSE DETECTION: Daha önce kullanılıp iptal edilmiş bir token tekrar geldi.
        // Normal kullanıcı bunu yapmaz (o zaten yenisini aldı). Demek ki token çalınmış.
        // Ne yapıyoruz: kullanıcının BÜTÜN oturumlarını kapatıyoruz. Hem saldırgan hem kullanıcı dışarıda,
        // kullanıcı şifresiyle tekrar girer, saldırgan giremez.
        if (existing.IsRevoked)
        {
            await RevokeAllAsync(existing.UserId, ct);
            return null;
        }

        if (existing.IsExpired(now)) return null;

        // ROTATION: eski token iptal, yenisi üretiliyor.
        var (newToken, newHash) = Generate();
        var expiresAt = now.AddDays(options.Value.RefreshTokenDays);

        existing.Revoke(now, replacedByHash: newHash);
        db.RefreshTokens.Add(new RefreshToken(existing.UserId, newHash, now, expiresAt));
        await db.SaveChangesAsync(ct);

        return new RefreshRotation(existing.UserId, newToken, expiresAt);
    }

    public async Task RevokeAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var existing = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (existing is null || existing.IsRevoked) return;

        existing.Revoke(time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
    }

    public async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        DateTime? now = time.GetUtcNow().UtcDateTime;

        // ExecuteUpdateAsync: satırları belleğe çekmeden tek bir UPDATE sorgusu çalıştırır.
        // UPDATE refresh_tokens SET "RevokedAt" = now WHERE "UserId" = ... AND "RevokedAt" IS NULL
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    /// <summary>
    /// 64 byte kriptografik rastgele sayı. Random() DEĞİL: Random tahmin edilebilir,
    /// RandomNumberGenerator işletim sisteminin güvenli kaynağını kullanır.
    /// </summary>
    private static (string Token, string Hash) Generate()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .Replace('+', '-').Replace('/', '_').TrimEnd('='); // URL/cookie güvenli hale getir
        return (token, Hash(token));
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
