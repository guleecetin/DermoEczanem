using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shop.Application.Abstractions;
using Shop.Infrastructure.Auth;
using Shop.Infrastructure.Identity;
using Shop.Infrastructure.Persistence;
using Shop.Infrastructure.Storage;

namespace Shop.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Default")
                 ?? throw new InvalidOperationException("ConnectionStrings:Default tanımlı değil.");

        services.AddDbContext<AppDbContext>(opt =>
            opt.UseNpgsql(cs, npg => npg.EnableRetryOnFailure(3)));

        // Biri IAppDbContext isterse, aynı istekteki AppDbContext'i ver (yeni bir tane OLUŞTURMA).
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.TryAddSingleton(TimeProvider.System);

        // Dosya deposu ve rol servisi (Gün 4.1)
        services.Configure<StorageOptions>(config.GetSection(StorageOptions.Section));
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddScoped<IUserRoleService, UserRoleService>();

        AddIdentity(services);
        AddJwt(services, config);

        return services;
    }

    private static void AddIdentity(IServiceCollection services)
    {
        // AddIdentityCore: cookie tabanlı login ekranları olmadan, sadece kullanıcı yönetimi.
        // API + JWT kullandığımız için AddIdentity yerine bunu seçiyoruz.
        services.AddIdentityCore<ApplicationUser>(o =>
            {
                // Şifre politikası
                o.Password.RequiredLength = 10;
                o.Password.RequireDigit = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireNonAlphanumeric = false;

                o.User.RequireUniqueEmail = true;

                // BRUTE FORCE KORUMASI: 5 hatalı denemede hesap 15 dk kilitlenir.
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders(); // 2FA (Authenticator) ve şifre sıfırlama token'ları için
    }

    private static void AddJwt(IServiceCollection services, IConfiguration config)
    {
        // ValidateOnStart: Key eksik/kısaysa uygulama HİÇ açılmaz. Hatayı production'da değil açılışta görürüz.
        services.AddOptions<JwtOptions>()
            .Bind(config.GetSection(JwtOptions.Section))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
                "Jwt:Issuer ve Jwt:Audience zorunlu.")
            .Validate(o => Encoding.UTF8.GetByteCount(o.Key) >= 32,
                "Jwt:Key en az 32 byte olmalı (HMAC-SHA256 için).")
            .ValidateOnStart();

        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Gelen her istekteki token şu kurallarla doğrulanır:
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false; // Claim isimlerini olduğu gibi bırak ("sub", "role")
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30), // Varsayılan 5 dk; süresi dolan token 5 dk daha geçerli olmasın
                    // "alg: none" saldırısına karşı: sadece bizim algoritmamızı kabul et
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    RoleClaimType = "role"
                };
            });
    }
}
