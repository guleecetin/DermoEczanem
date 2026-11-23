namespace Shop.Application.Common;

/// <summary>
/// Sayfalı cevap. Frontend "Toplam 243 ürün, 13 sayfa" yazabilsin diye sadece ürünleri değil
/// toplam sayıyı da dönüyoruz.
/// </summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;
    private const int MaxPage = 10_000;

    /// <summary>
    /// GÜVENLİK: İstemciden gelen sayılara asla olduğu gibi güvenme.
    /// pageSize=1000000 → 50'ye düşer (DoS koruması).
    /// page=-5 → 1 olur. page=2147483647 → 10.000 olur; yoksa (page-1)*size taşar (int overflow) ve 500 hatası çıkar.
    /// </summary>
    public static (int Page, int PageSize) Normalize(int? page, int? pageSize) =>
        (Math.Clamp(page ?? 1, 1, MaxPage), Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));
}
