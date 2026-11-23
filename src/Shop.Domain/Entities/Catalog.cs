using Shop.Domain.Common;

namespace Shop.Domain.Entities;

public class Brand : BaseEntity
{
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public string? LogoUrl { get; private set; }

    private Brand() { }
    public Brand(string name, string? logoUrl = null) => Rename(name, logoUrl);

    public void Rename(string name, string? logoUrl)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Marka adı boş olamaz.");
        if (name.Trim().Length > 100) throw new DomainException("Marka adı en fazla 100 karakter olabilir.");
        Name = name.Trim();
        Slug = Common.Slug.From(name);
        LogoUrl = logoUrl;
    }
}

/// <summary>
/// Kendine referans veren ağaç yapısı: Cilt Bakımı → Yüz Bakımı → Serum.
/// ParentId null ise kök kategoridir.
/// Slug unique index'li (config'de) — Mukada'daki "bebek-dus-jeli" / "bebek-dus-jeli-1" tekrarı olmaz.
/// </summary>
public class Category : BaseEntity
{
    public string Name { get; private set; } = null!;
    public string Slug { get; private set; } = null!;
    public int SortOrder { get; private set; }

    public Guid? ParentId { get; private set; }
    public Category? Parent { get; private set; }

    private readonly List<Category> _children = [];
    public IReadOnlyCollection<Category> Children => _children.AsReadOnly();

    private Category() { }
    public Category(string name, Guid? parentId = null, int sortOrder = 0)
    {
        Update(name, sortOrder);
        ParentId = parentId;
    }

    public void Update(string name, int sortOrder)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("Kategori adı boş olamaz.");
        if (name.Trim().Length > 100) throw new DomainException("Kategori adı en fazla 100 karakter olabilir.");
        Name = name.Trim();
        Slug = Common.Slug.From(name);
        SortOrder = sortOrder;
    }

    public void MoveTo(Guid? newParentId)
    {
        if (newParentId == Id) throw new DomainException("Kategori kendisinin altına taşınamaz.");
        ParentId = newParentId;
    }
}
