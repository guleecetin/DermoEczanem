import { useEffect, useState } from "react";
import { Link } from "react-router";
import { apiFetch } from "../../auth/api";
import { formatPrice } from "../../format";
import { orderStatusColors, orderStatusLabels } from "./orderStatus";

// Backend'deki OrderSummary record'u
type OrderSummary = {
  orderNumber: string;
  status: string;
  customerType: string;
  customerName: string;
  itemCount: number;
  total: number;
  createdAt: string;
};

const tabs = ["", "PendingPayment", "Paid", "Preparing", "Shipped", "Delivered", "Cancelled"];

export function AdminOrdersPage() {
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const [data, setData] = useState<{ items: OrderSummary[]; totalCount: number } | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    const filter = status ? `&status=${status}` : "";
    apiFetch(`/api/admin/orders?page=${page}&pageSize=20${filter}`, { signal: controller.signal })
      .then((r) => r.json())
      .then(setData)
      .catch(() => {}); // Abort hatası: sekme hızlı değişti, eski isteği umursamıyoruz
    return () => controller.abort();
  }, [status, page]);

  const totalPages = data ? Math.max(1, Math.ceil(data.totalCount / 20)) : 1;

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Siparişler</h1>

      <div className="mb-4 flex flex-wrap gap-2">
        {tabs.map((t) => (
          <button
            key={t || "all"}
            onClick={() => {
              setStatus(t);
              setPage(1); // Filtre değişince ilk sayfaya dön
            }}
            className={`rounded-md px-3 py-1.5 text-sm ${
              status === t ? "bg-emerald-800 text-white" : "border border-slate-300 text-slate-700"
            }`}
          >
            {t ? orderStatusLabels[t] : "Tümü"}
          </button>
        ))}
      </div>

      {!data ? (
        <p>Yükleniyor...</p>
      ) : data.items.length === 0 ? (
        <p className="text-slate-600">Sipariş yok.</p>
      ) : (
        <div className="overflow-x-auto rounded-lg border border-slate-200 bg-white">
          <table className="w-full text-left text-sm">
            <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
              <tr>
                <th className="px-4 py-3 font-medium">Sipariş No</th>
                <th className="px-4 py-3 font-medium">Müşteri</th>
                <th className="px-4 py-3 font-medium">Tarih</th>
                <th className="px-4 py-3 font-medium">Ürün</th>
                <th className="px-4 py-3 text-right font-medium">Tutar</th>
                <th className="px-4 py-3 font-medium">Durum</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((o) => (
                <tr key={o.orderNumber} className="border-b border-slate-100 last:border-0 hover:bg-slate-50">
                  <td className="px-4 py-3">
                    <Link to={`/admin/siparisler/${o.orderNumber}`} className="font-medium text-emerald-800 hover:underline">
                      {o.orderNumber}
                    </Link>
                  </td>
                  <td className="px-4 py-3">
                    {o.customerName}
                    {o.customerType === "Dealer" && (
                      <span className="ml-2 rounded bg-slate-100 px-1.5 py-0.5 text-xs text-slate-600">Bayi</span>
                    )}
                  </td>
                  <td className="px-4 py-3 text-slate-500">{new Date(o.createdAt).toLocaleString("tr-TR")}</td>
                  <td className="px-4 py-3">{o.itemCount}</td>
                  <td className="px-4 py-3 text-right">{formatPrice(o.total)}</td>
                  <td className="px-4 py-3">
                    <span className={`rounded-full px-2 py-0.5 text-xs ${orderStatusColors[o.status]}`}>
                      {orderStatusLabels[o.status]}
                    </span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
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