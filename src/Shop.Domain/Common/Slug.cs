using System.Text;
using System.Text.RegularExpressions;

namespace Shop.Domain.Common;

/// <summary>
/// "Bioderma Atoderm Krem 200 ml" → "bioderma-atoderm-krem-200-ml"
/// SEO dostu URL için. Türkçe karakterleri elle çeviriyoruz çünkü
/// .NET'in genel normalizasyonu "ı" harfini doğru çevirmiyor.
/// </summary>
public static partial class Slug
{
    public static string From(string text)
    {
        var map = new Dictionary<char, char>
        {
            ['ç'] = 'c', ['ğ'] = 'g', ['ı'] = 'i', ['ö'] = 'o', ['ş'] = 's', ['ü'] = 'u',
            ['Ç'] = 'c', ['Ğ'] = 'g', ['İ'] = 'i', ['Ö'] = 'o', ['Ş'] = 's', ['Ü'] = 'u'
        };

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
            sb.Append(map.TryGetValue(ch, out var r) ? r : char.ToLowerInvariant(ch));

        var slug = NonAlphanumeric().Replace(sb.ToString(), "-").Trim('-');
        return slug;
    }

    // [GeneratedRegex]: regex derleme zamanında üretilir, runtime'da hızlı çalışır.
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}
