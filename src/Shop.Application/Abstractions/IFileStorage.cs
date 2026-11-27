namespace Shop.Application.Abstractions;

/// <summary>
/// Dosyaların NEREDE saklandığını Application bilmiyor. Bugün sunucunun diski,
/// yarın Azure Blob / S3 olabilir; sadece Infrastructure'daki implementasyon değişir.
/// </summary>
public interface IFileStorage
{
    /// <summary>Dosyayı kaydeder, dosyaya ulaşmak için bir ANAHTAR döner (ör. "dealer-docs/3f2a...pdf").</summary>
    Task<string> SaveAsync(Stream content, string extension, string folder, CancellationToken ct);

    /// <summary>Anahtara karşılık gelen dosyayı açar. Yoksa null.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);

    /// <summary>Dosyayı siler. Yoksa sessizce geçer (telafi/temizlik işlemlerinde kullanılıyor).</summary>
    Task DeleteAsync(string key, CancellationToken ct);
}

/// <summary>Rol atama. UserManager (Identity) Infrastructure'da kaldığı için arada interface var.</summary>
public interface IUserRoleService
{
    Task AddToRoleAsync(Guid userId, string role, CancellationToken ct);
}
