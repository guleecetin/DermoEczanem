import { useEffect, useState, type FormEvent } from "react";

// Backend'deki BrandDto ve CategoryNode record'ları
type Brand = { id: string; name: string; slug: string };
type CategoryNode = { id: string; name: string; slug: string; children: CategoryNode[] };

type Props = {
  params: URLSearchParams;                         // Şu an seçili filtreler (veri aşağı)
  onChange: (key: string, value: string) => void; // Filtre değişti (olay yukarı)
  onClear: () => void;
};

export function ProductFilters({ params, onChange, onClear }: Props) {
  const [brands, setBrands] = useState<Brand[]>([]);
  const [categories, setCategories] = useState<CategoryNode[]>([]);

  // Fiyat kutuları: her tuşta değil, "Uygula"ya basınca URL'e yazılsın
  const [minPrice, setMinPrice] = useState(params.get("minPrice") ?? "");
  const [maxPrice, setMaxPrice] = useState(params.get("maxPrice") ?? "");

  // Marka ve kategori listesi herkese açık ve fiyat içermiyor → düz fetch yeterli
  useEffect(() => {
    fetch("/api/brands").then((r) => r.json()).then(setBrands);
    fetch("/api/categories").then((r) => r.json()).then(setCategories);
  }, []);

  const selectedBrand = params.get("brand") ?? "";
  const selectedCategory = params.get("category") ?? "";

  const applyPrice = (e: FormEvent) => {
    e.preventDefault();
    onChange("minPrice", minPrice);
    onChange("maxPrice", maxPrice);
  };

  const clearAll = () => {
    setMinPrice("");
    setMaxPrice("");
    onClear();
  };

  // Kategori ağacı: her düğüm kendi çocuklarını çizer (recursive bileşen).
  // Backend'deki CategoryService.TreeAsync'in ürettiği ağacın frontend karşılığı.
  const renderCategories = (nodes: CategoryNode[], depth: number) =>
    nodes.map((c) => (
      <li key={c.id}>
        <button
          onClick={() => onChange("category", selectedCategory === c.slug ? "" : c.slug)} // Tekrar tıklayınca kaldır
          style={{ paddingLeft: depth * 12 }}
          className={`block w-full rounded px-2 py-1 text-left text-sm ${
            selectedCategory === c.slug ? "bg-emerald-50 font-medium text-emerald-800" : "text-slate-700 hover:bg-slate-50"
          }`}
        >
          {c.name}
        </button>
        {c.children.length > 0 && <ul>{renderCategories(c.children, depth + 1)}</ul>}
      </li>
    ));

  const sectionTitle = "mb-2 text-xs font-semibold uppercase tracking-wide text-slate-500";

  return (
    <aside className="space-y-6 rounded-lg border border-slate-200 bg-white p-4">
      <div>
        <p className={sectionTitle}>Kategori</p>
        <ul>{renderCategories(categories, 0)}</ul>
      </div>

      <div>
        <p className={sectionTitle}>Marka</p>
        <ul>
          {brands.map((b) => (
            <li key={b.id}>
              <label className="flex cursor-pointer items-center gap-2 px-2 py-1 text-sm text-slate-700">
                <input
                  type="radio"
                  name="brand"
                  checked={selectedBrand === b.slug}
                  onChange={() => onChange("brand", b.slug)}
                />
                {b.name}
              </label>
            </li>
          ))}
        </ul>
      </div>

      <form onSubmit={applyPrice}>
        <p className={sectionTitle}>Fiyat (₺)</p>
        <div className="flex items-center gap-2">
          <input
            type="number"
            min={0}
            value={minPrice}
            onChange={(e) => setMinPrice(e.target.value)}
            placeholder="En az"
            className="w-full rounded-md border border-slate-300 px-2 py-1.5 text-sm"
          />
          <span className="text-slate-400">–</span>
          <input
            type="number"
            min={0}
            value={maxPrice}
            onChange={(e) => setMaxPrice(e.target.value)}
            placeholder="En çok"
            className="w-full rounded-md border border-slate-300 px-2 py-1.5 text-sm"
          />
        </div>
        <button className="mt-2 w-full rounded-md border border-slate-300 py-1.5 text-sm text-slate-700 hover:bg-slate-50">
          Uygula
        </button>
      </form>

      <button onClick={clearAll} className="text-sm text-red-700 hover:underline">
        Filtreleri temizle
      </button>
    </aside>
  );
}