using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shop.Application.Abstractions;

namespace Shop.Infrastructure.Auth;

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider time) : ITokenService
{
    // Ara biletin audience'ı ana token'dan FARKLI. JwtBearer sadece "shop-web" kabul ettiği için
    // ara bilet ile /api/... isteği atılırsa 401 alınır. Bilet sadece 2FA adımında işe yarar.
    private const string ChallengeAudience = "shop-2fa";
    private const int ChallengeMinutes = 5;

    public AccessToken CreateAccessToken(Guid userId, string email, IEnumerable<string> roles, bool mfa)
    {
        var jwt = options.Value;
        var now = time.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(jwt.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        // "amr" = Authentication Methods References (standart bir claim adı).
        // "mfa" değeri: kullanıcı şifre + 2FA koduyla girdi. AdminOnly politikası bunu arıyor.
        if (mfa) claims.Add(new Claim("amr", "mfa"));

        return new AccessToken(CreateToken(claims, jwt.Audience, now, expires), expires);
    }

    public string CreateTwoFactorChallenge(Guid userId)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var claims = new List<Claim> { new(JwtRegisteredClaimNames.Sub, userId.ToString()) };
        return CreateToken(claims, ChallengeAudience, now, now.AddMinutes(ChallengeMinutes));
    }

    public async Task<Guid?> ValidateTwoFactorChallengeAsync(string challengeToken)
    {
        var jwt = options.Value;
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(challengeToken, new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = ChallengeAudience, // Sadece ara bilet kabul edilir, normal access token değil
            IssuerSigningKey = SigningKey(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ClockSkew = TimeSpan.FromSeconds(30)
        });

        if (!result.IsValid) return null;

        return result.Claims.TryGetValue(JwtRegisteredClaimNames.Sub, out var sub)
               && Guid.TryParse(sub?.ToString(), out var id)
            ? id
            : null;
    }

    private string CreateToken(List<Claim> claims, string audience, DateTime now, DateTime expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Value.Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(SigningKey(), SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private SymmetricSecurityKey SigningKey() => new(Encoding.UTF8.GetBytes(options.Value.Key));
}
