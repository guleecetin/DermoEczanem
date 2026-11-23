using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shop.Application.Auth;

namespace Shop.Infrastructure.Identity;

/// <summary>
/// Uygulama açılırken rolleri ve ilk admin kullanıcıyı oluşturur.
/// Admin şifresi kodda değil, config'te. Production'da environment variable'dan gelecek.
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config)
    {
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole<Guid>(role));
        }

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(email) is not null) return; // Zaten var, tekrar oluşturma

        var admin = new ApplicationUser
        {
            FullName = "Yönetici",
            Email = email,
            UserName = email,
            EmailConfirmed = true
        };

        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                "Admin oluşturulamadı: " + string.Join(", ", result.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(admin, Roles.Admin);
    }
}
