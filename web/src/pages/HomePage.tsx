import { useEffect, useState } from "react";
import { useSearchParams } from "react-router";
import type { PagedResult, Product } from "../types";
import { ProductCard } from "../components/ProductCard";
import { ProductFilters } from "../components/ProductFilters";
import { Pagination } from "../components/Pagination";
import { apiFetch } from "../auth/api";
import { useAuth } from "../auth/AuthContext";
import { useDebounce } from "../hooks/useDebounce";

const sortOptions = [
  { value: "newest", label: "En yeni" },
  { value: "price_asc", label: "Fiyat: artan" },
  { value: "price_desc", label: "Fiyat: azalan" },
  { value: "name", label: "İsim (A-Z)" },
];

const PAGE_SIZE = 12;

export function HomePage() {
  const { user, loading } = useAuth();
  const [params, setParams] = useSearchParams();
  const [result, setResult] = useState<PagedResult<Product> | null>(null);

  // Arama kutusu: yazılan metin anında ekranda görünsün diye ayrı bir state.
  // URL'e ise debounce'lu hali yazılıyor.
  const [search, setSearch] = useState(params.get("q") ?? "");
  const debouncedSearch = useDebounce(search.trim());

  const sort = params.get("sort") ?? "newest";
  const page = Number(params.get("page") ?? "1");

  // Bir URL parametresini değiştir. Boş değer → parametreyi sil (URL temiz kalsın).
  // Sayfa dışında bir şey değişirse 1. sayfaya dön (3. sayfadayken filtre değişince boş sayfa görmeyelim).
  const setParam = (key: string, value: string) => {
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        if (value) next.set(key, value);
        else next.delete(key);
        if (key !== "page") next.delete("page");
        return next;
      },
      { replace: key === "q" } // Sadece aramada geçmişe kayıt ekleme (her harf ayrı kayıt olmasın)
    );
  };

  const clearFilters = () => {
    setSearch("");
    setParams(new URLSearchParams());
  };

  // Kullanıcı yazmayı bırakınca URL'i güncelle
  useEffect(() => {
    if (debouncedSearch !== (params.get("q") ?? "")) setParam("q", debouncedSearch);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debouncedSearch]);

  // URL değişince (veya kullanıcı değişince) ürünleri çek
  useEffect(() => {
    if (loading) return;
    const controller = new AbortController();
    const query = new URLSearchParams(params);
    query.set("pageSize", String(PAGE_SIZE));
    apiFetch(`/api/products?${query.toString()}`, { signal: controller.signal })
      .then((res) => res.json())
      .then(setResult)
      .catch(() => {}); // Abort: yeni istek eskisini iptal etti
    return () => controller.abort();
  }, [params, user, loading]);

  return (
    <div>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold text-slate-900">Ürünler</h1>

        <div className="flex flex-wrap gap-2">
          <input
            type="search"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Ürün veya marka ara..."
            className="w-64 rounded-md border border-slate-300 px-3 py-2 text-sm"
          />
          <select
            value={sort}
            onChange={(e) => setParam("sort", e.target.value === "newest" ? "" : e.target.value)}
            className="rounded-md border border-slate-300 px-3 py-2 text-sm"
          >
            {sortOptions.map((o) => (
              <option key={o.value} value={o.value}>{o.label}</option>
            ))}
          </select>
        </div>
      </div>

      {/* Geniş ekranda solda 240px panel + sağda ürünler; telefonda alt alta */}
      <div className="grid gap-6 lg:grid-cols-[240px_1fr]">
        <ProductFilters params={params} onChange={setParam} onClear={clearFilters} />

        <section>
          {!result ? (
            <p>Yükleniyor...</p>
          ) : result.items.length === 0 ? (
            <p className="text-slate-600">Bu filtrelere uygun ürün bulunamadı.</p>
          ) : (
            <>
              <p className="mb-3 text-sm text-slate-500">{result.totalCount} ürün</p>
              <div className="grid grid-cols-2 gap-4 md:grid-cols-3">
                {result.items.map((p) => (
                  <ProductCard key={p.id} product={p} />
                ))}
              </div>
              <Pagination
                page={page}
                totalPages={result.totalPages}
                onChange={(p) => setParam("page", String(p))}
              />
            </>
          )}
        </section>
      </div>
    </div>
  );
}