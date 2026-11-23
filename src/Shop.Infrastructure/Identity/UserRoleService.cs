using Microsoft.AspNetCore.Identity;
using Shop.Application.Abstractions;

namespace Shop.Infrastructure.Identity;

public sealed class UserRoleService(UserManager<ApplicationUser> users) : IUserRoleService
{
    public async Task AddToRoleAsync(Guid userId, string role, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString())
                   ?? throw new InvalidOperationException("Kullanıcı bulunamadı.");

        if (await users.IsInRoleAsync(user, role)) return; // Zaten varsa tekrar ekleme

        var result = await users.AddToRoleAsync(user, role);
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(e => e.Description)));
    }
}
