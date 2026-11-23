namespace Shop.Infrastructure.Auth;

/// <summary>
/// appsettings'teki "Jwt" bölümü bu sınıfa bağlanır (Options pattern).
/// Kodun her yerinde config["Jwt:Key"] gibi string okumak yerine tipli nesne kullanıyoruz.
/// </summary>
public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string Key { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}
