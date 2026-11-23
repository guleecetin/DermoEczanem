namespace Shop.Domain.Common;

/// <summary>
/// Tüm entity'lerin atası.
/// Guid kullanıyoruz: ID'ler tahmin edilemez olur (/urun/5 yerine /urun/3f2a...),
/// böylece biri ID'yi 1 artırarak başkasının siparişine ulaşamaz (IDOR saldırısı).
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7(); // v7: zamana göre sıralı, index dostu

    // Bu alanları elle set etmiyoruz, AppDbContext.SaveChanges otomatik dolduruyor.
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Soft delete: ürünü silince eski siparişler bozulmasın, sadece gizlensin.
    public bool IsDeleted { get; set; }
}
