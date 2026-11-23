import { useEffect, useState } from "react";
import { Link } from "react-router";
import { apiFetch } from "../../auth/api";
import { formatPrice } from "../../format";
import type { AdminProduct, PagedResult } from "../../types";

export function AdminProductsPage() {
  const [result, setResult] = useState<PagedResult<AdminProduct> | null>(null);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [query, setQuery] = useState(""); // Aramayı her harfte değil, "Ara"ya basınca çalıştırıyoruz

  useEffect(() => {
    const params = new URLSearchParams({ page: String(page), pageSize: "20" });
    if (query) params.set("q", query);

    apiFetch(`/api/admin/products?${params}`)
      .then((res) => res.json())
      .then((data: PagedResult<AdminProduct>) => setResult(data));
  }, [page, query]); // Sayfa veya arama değişince tekrar çek

  return (
    <div>
      <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold text-slate-900">Ürünler</h1>
        <Link to="/admin/urunler/yeni" className="rounded-md bg-emerald-800 px-4 py-2 text-sm font-medium text-white">
          + Yeni ürün
        </Link>
      </div>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          setPage(1);
          setQuery(search.trim());
        }}
        className="mb-4 flex gap-2"
      >
        <input
          id="search"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Ürün adı, marka veya barkod"
          className="min-w-0 flex-1 rounded-md border border-slate-300 px-3 py-2 text-sm"
        />
        <button className="rounded-md border border-slate-300 px-4 py-2 text-sm">Ara</button>
      </form>

      {!result ? (
        <p>Yükleniyor...</p>
      ) : result.items.length === 0 ? (
        <p className="text-slate-600">Ürün bulunamadı.</p>
      ) : (
        <>
          <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
            <table className="w-full text-sm">
              <thead className="border-b border-slate-200 text-left text-slate-500">
                <tr>
                  <th className="px-4 py-3 font-medium">Ürün</th>
                  <th className="px-4 py-3 text-right font-medium">Perakende</th>
                  <th className="px-4 py-3 text-right font-medium">Bayi</th>
                  <th className="px-4 py-3 text-right font-medium">Stok</th>
                  <th className="px-4 py-3 font-medium">Durum</th>
                  <th className="px-4 py-3"></th>
                </tr>
              </thead>
              <tbody>
                {result.items.map((p) => (
                  <tr key={p.id} className="border-b border-slate-100 last:border-0">
                    <td className="px-4 py-3">
                      <p className="font-medium text-slate-900">{p.name}</p>
                      <p className="text-xs text-slate-500">{p.brandName} · {p.categoryName}</p>
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums">{formatPrice(p.retailPrice)}</td>
                    <td className="px-4 py-3 text-right tabular-nums">{formatPrice(p.dealerPrice)}</td>
                    <td className={`px-4 py-3 text-right tabular-nums ${p.stock === 0 ? "font-medium text-red-600" : ""}`}>
                      {p.stock}
                    </td>
                    <td className="px-4 py-3">
                      <span className={`rounded px-2 py-0.5 text-xs ${p.isActive ? "bg-emerald-50 text-emerald-800" : "bg-slate-100 text-slate-500"}`}>
                        {p.isActive ? "Satışta" : "Pasif"}
                      </span>
                    </td>
                    <td className="px-4 py-3 text-right">
                      <Link to={`/admin/urunler/${p.id}`} className="text-emerald-800">Düzenle</Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {/* Sayfalama: backend'deki PagedResult'ın totalPages'ini kullanıyoruz */}
          <div className="mt-4 flex items-center justify-between text-sm text-slate-600">
            <span>Toplam {result.totalCount} ürün</span>
            <div className="flex items-center gap-2">
              <button disabled={page <= 1} onClick={() => setPage(page - 1)}
                className="rounded border border-slate-300 px-3 py-1 disabled:opacity-40">Önceki</button>
              <span className="tabular-nums">{result.page} / {Math.max(result.totalPages, 1)}</span>
              <button disabled={page >= result.totalPages} onClick={() => setPage(page + 1)}
                className="rounded border border-slate-300 px-3 py-1 disabled:opacity-40">Sonraki</button>
            </div>
          </div>
        </>
      )}
    </div>
  );
}