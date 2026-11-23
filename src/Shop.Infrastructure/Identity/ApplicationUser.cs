using Microsoft.AspNetCore.Identity;

namespace Shop.Infrastructure.Identity;

/// <summary>
/// IdentityUser hazır olarak şunları getiriyor: Email, PasswordHash, LockoutEnd,
/// AccessFailedCount, TwoFactorEnabled, SecurityStamp...
/// Biz sadece eksik olanı ekliyoruz.
///
/// Neden Domain'de değil de Infrastructure'da? Çünkü IdentityUser bir ASP.NET paketi.
/// Domain'e koysak Domain pakete bağımlı olurdu, Clean Architecture bozulurdu.
/// </summary>
public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.CreateVersion7();

    public string FullName { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
