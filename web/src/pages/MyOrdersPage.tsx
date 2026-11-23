import { useEffect, useState } from "react";
import { Link, Navigate } from "react-router";
import { apiFetch } from "../auth/api";
import { useAuth } from "../auth/AuthContext";
import { formatPrice } from "../format";
import { orderStatusColors, orderStatusLabels } from "./admin/orderStatus";

// Backend'deki OrderSummary record'u
type OrderSummary = {
  orderNumber: string;
  status: string;
  itemCount: number;
  total: number;
  createdAt: string;
};

type Paged = { items: OrderSummary[]; totalCount: number };

export function MyOrdersPage() {
  const { user, loading } = useAuth();
  const [page, setPage] = useState(1);
  const [data, setData] = useState<Paged | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!user) return; // Giriş yoksa istek atma
    const controller = new AbortController();
    // DİKKAT: Hiçbir kullanıcı id'si göndermiyoruz. Backend kimin olduğunu token'dan biliyor.
    apiFetch(`/api/orders?page=${page}&pageSize=10`, { signal: controller.signal })
      .then((r) => r.json())
      .then(setData)
      .catch(() => {});
    return () => controller.abort();
  }, [user, page]);

  // Hook'lardan SONRA erken dönüşler
  if (loading) return <p>Yükleniyor...</p>;
  if (!user) return <Navigate to="/giris?next=/siparislerim" replace />;

  const cancel = async (orderNumber: string) => {
    if (!window.confirm(`${orderNumber} iptal edilsin mi?`)) return;
    setError(null);
    const res = await apiFetch(`/api/orders/${orderNumber}/cancel`, { method: "POST" });
    if (!res.ok) {
      const body = await res.json().catch(() => null);
      setError(body?.title ?? "Sipariş iptal edilemedi.");
      return;
    }
    // Listeyi baştan çekmek yerine sadece bu satırı güncelle. YENİ nesne üretiyoruz (immutable update).
    setData((d) =>
      d && { ...d, items: d.items.map((o) => (o.orderNumber === orderNumber ? { ...o, status: "Cancelled" } : o)) }
    );
  };

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / 10)) : 1;

  return (
    <div className="mx-auto max-w-3xl">
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Siparişlerim</h1>

      {error && <p className="mb-4 rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">{error}</p>}

      {!data ? (
        <p>Yükleniyor...</p>
      ) : data.items.length === 0 ? (
        <div className="rounded-lg border border-slate-200 bg-white p-6 text-center">
          <p className="mb-3 text-slate-600">Henüz siparişin yok.</p>
          <Link to="/" className="text-emerald-800 hover:underline">Alışverişe başla →</Link>
        </div>
      ) : (
        <ul className="space-y-3">
          {data.items.map((o) => (
            <li key={o.orderNumber} className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-slate-200 bg-white p-4">
              <div>
                <Link to={`/siparis/${o.orderNumber}`} className="font-medium text-slate-900 hover:underline">
                  {o.orderNumber}
                </Link>
                <p className="text-sm text-slate-500">
                  {new Date(o.createdAt).toLocaleDateString("tr-TR")} · {o.itemCount} ürün · {formatPrice(o.total)}
                </p>
              </div>

              <div className="flex items-center gap-3">
                <span className={`rounded-full px-2 py-0.5 text-xs ${orderStatusColors[o.status]}`}>
                  {orderStatusLabels[o.status]}
                </span>
                {/* Backend kuralı: müşteri sadece ödenmemiş siparişi iptal edebilir */}
                {o.status === "PendingPayment" && (
                  <button onClick={() => cancel(o.orderNumber)} className="text-sm text-red-700 hover:underline">
                    İptal et
                  </button>
                )}
              </div>
            </li>
          ))}
        </ul>
      )}

      {data && totalPages > 1 && (
        <div className="mt-4 flex items-center gap-3 text-sm">
          <button disabled={page <= 1} onClick={() => setPage(page - 1)} className="rounded-md border px-3 py-1.5 disabled:opacity-40">
            Önceki
          </button>
          <span>{page} / {totalPages}</span>
          <button disabled={page >= totalPages} onClick={() => setPage(page + 1)} className="rounded-md border px-3 py-1.5 disabled:opacity-40">
            Sonraki
          </button>
        </div>
      )}
    </div>
  );
}