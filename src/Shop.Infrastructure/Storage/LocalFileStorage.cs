using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shop.Application.Abstractions;

namespace Shop.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>
    /// Proje klasörüne göre yol. ÖNEMLİ: wwwroot'un DIŞINDA.
    /// wwwroot içinde olsaydı herkes /uploads/... adresinden bayilerin vergi levhalarını indirebilirdi.
    /// </summary>
    public string Root { get; set; } = "App_Data/uploads";
}

/// <summary>Dosyaları sunucunun diskinde saklar. Production'da S3/Azure Blob implementasyonuyla değiştirilebilir.</summary>
public sealed class LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment env) : IFileStorage
{
    private string Root => Path.GetFullPath(Path.Combine(env.ContentRootPath, options.Value.Root));

    public async Task<string> SaveAsync(Stream content, string extension, string folder, CancellationToken ct)
    {
        // Dosya adı tamamen bizim ürettiğimiz rastgele bir Guid. Kullanıcının verdiği isim hiç kullanılmıyor.
        var key = $"{folder}/{Guid.NewGuid():N}{extension}";
        var path = ResolveSafe(key);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // FileMode.CreateNew: aynı isimde dosya varsa ÜZERİNE YAZMA, hata ver.
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        await content.CopyToAsync(file, ct);
        return key;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        var path = ResolveSafe(key);
        Stream? stream = File.Exists(path) ? File.OpenRead(path) : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var path = ResolveSafe(key); // Silmede de path traversal kontrolü: "../../" ile başka dosya silinemez
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    /// <summary>
    /// PATH TRAVERSAL KORUMASI: Anahtar "../../appsettings.json" gibi bir şey olsa bile
    /// çözülen tam yol depo klasörünün DIŞINA çıkamaz. Çıkıyorsa reddet.
    /// </summary>
    private string ResolveSafe(string key)
    {
        var root = Root;
        var full = Path.GetFullPath(Path.Combine(root, key));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Geçersiz dosya yolu.");
        return full;
    }
}
