namespace Shop.Application.Common;

/// <summary>
/// "Magic bytes": her dosya formatının ilk byte'ları sabittir. Uzantı ve Content-Type istemcinin
/// kontrolündedir, bu yüzden dosyanın GERÇEKTEN o formatta olup olmadığına içeriğinden bakıyoruz.
/// Bayi belgesi ve ürün görseli aynı kontrolü kullanabilsin diye ayrı bir sınıfta.
/// </summary>
public static class FileSignatures
{
    private static ReadOnlySpan<byte> Pdf => "%PDF"u8;
    private static ReadOnlySpan<byte> Png => new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static ReadOnlySpan<byte> Jpeg => new byte[] { 0xFF, 0xD8, 0xFF };
    private static ReadOnlySpan<byte> Riff => "RIFF"u8;
    private static ReadOnlySpan<byte> Webp => "WEBP"u8;

    public static bool Matches(ReadOnlySpan<byte> data, string extension) => extension switch
    {
        ".pdf" => data.StartsWith(Pdf),
        ".png" => data.StartsWith(Png),
        ".jpg" or ".jpeg" => data.StartsWith(Jpeg),
        // WebP: "RIFF" + 4 byte dosya boyu + "WEBP"
        ".webp" => data.Length >= 12 && data.StartsWith(Riff) && data.Slice(8, 4).SequenceEqual(Webp),
        _ => false
    };
}
