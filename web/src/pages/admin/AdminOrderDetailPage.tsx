import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import { apiFetch } from "../../auth/api";
import { formatPrice } from "../../format";
import { orderStatusColors, orderStatusLabels } from "./orderStatus";

// Backend'deki OrderDto record'u
type AdminOrder = {
  orderNumber: string;
  status: string;
  customerType: string;
  items: { productId: string; productName: string; barcode: string; unitPrice: number; quantity: number; lineTotal: number }[];
  subTotal: number;
  shippingCost: number;
  total: number;
  shippingFullName: string;
  shippingPhone: string;
  shippingAddress: string;
  shippingCity: string;
  trackingNumber: string | null;
  createdAt: string;
};

// Backend'de Cancel(): kargoya verildikten sonra iptal yok
const cancellable = ["PendingPayment", "Paid", "Preparing"];

export function AdminOrderDetailPage() {
  const { orderNumber } = useParams();
  const [order, setOrder] = useState<AdminOrder | null>(null);
  const [notFound, setNotFound] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [paymentRef, setPaymentRef] = useState("");
  const [tracking, setTracking] = useState("");

  useEffect(() => {
    apiFetch(`/api/admin/orders/${orderNumber}`).then(async (r) => {
      if (r.status === 404) return setNotFound(true);
      setOrder(await r.json());
    });
  }, [orderNumber]);

  // Bütün işlemler aynı kalıp: POST at, cevap olarak güncel siparişi al, ekrana bas.
  const act = async (action: string, body?: object) => {
    setError(null);
    setBusy(true); // Çift tıklamayı engelle
    try {
      const res = await apiFetch(`/api/admin/orders/${orderNumber}/${action}`, {
        method: "POST",
        body: body ? JSON.stringify(body) : undefined,
      });
      const data = await res.json().catch(() => null);
      if (!res.ok) {
        setError(data?.title ?? "İşlem yapılamadı.");
        return;
      }
      setOrder(data); // Backend güncel OrderDto döndürüyor, tekrar GET atmaya gerek yok
    } finally {
      setBusy(false);
    }
  };

  if (notFound) return <p>Sipariş bulunamadı.</p>;
  if (!order) return <p>Yükleniyor...</p>;

  return (
    <div className="max-w-3xl">
      <Link to="/admin/siparisler" className="text-sm text-slate-500 hover:underline">← Siparişler</Link>

      <div className="mt-2 mb-6 flex flex-wrap items-center gap-3">
        <h1 className="text-2xl font-semibold text-slate-900">{order.orderNumber}</h1>
        <span className={`rounded-full px-2 py-0.5 text-xs ${orderStatusColors[order.status]}`}>
          {orderStatusLabels[order.status]}
        </span>
        {order.customerType === "Dealer" && (
          <span className="rounded bg-slate-100 px-1.5 py-0.5 text-xs text-slate-600">Bayi siparişi</span>
        )}
      </div>

      {error && <p className="mb-4 rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">{error}</p>}

      {/* İşlemler: duruma göre sadece geçerli olan gösterilir. Asıl kural backend'de. */}
      <section className="mb-6 rounded-lg border border-slate-200 bg-white p-4">
        <h2 className="mb-3 font-medium text-slate-900">İşlem</h2>

        {order.status === "PendingPayment" && (
          <form onSubmit={(e) => { e.preventDefault(); act("paid", { paymentReference: paymentRef }); }} className="flex flex-wrap gap-2">
            <input
              required
              value={paymentRef}
              onChange={(e) => setPaymentRef(e.target.value)}
              placeholder="Ödeme referansı (ör. havale dekont no)"
              className="min-w-0 flex-1 rounded-md border border-slate-300 px-3 py-2 text-sm"
            />
            <button disabled={busy} className="rounded-md bg-emerald-800 px-3 py-2 text-sm text-white disabled:opacity-50">
              Ödendi işaretle
            </button>
          </form>
        )}

        {order.status === "Paid" && (
          <button disabled={busy} onClick={() => act("preparing")} className="rounded-md bg-emerald-800 px-3 py-2 text-sm text-white disabled:opacity-50">
            Hazırlanmaya başla
          </button>
        )}

        {order.status === "Preparing" && (
          <form onSubmit={(e) => { e.preventDefault(); act("ship", { trackingNumber: tracking }); }} className="flex flex-wrap gap-2">
            <input
              required
              value={tracking}
              onChange={(e) => setTracking(e.target.value)}
              placeholder="Kargo takip numarası"
              className="min-w-0 flex-1 rounded-md border border-slate-300 px-3 py-2 text-sm"
            />
            <button disabled={busy} className="rounded-md bg-emerald-800 px-3 py-2 text-sm text-white disabled:opacity-50">
              Kargoya ver
            </button>
          </form>
        )}

        {order.status === "Shipped" && (
          <button disabled={busy} onClick={() => act("delivered")} className="rounded-md bg-emerald-800 px-3 py-2 text-sm text-white disabled:opacity-50">
            Teslim edildi
          </button>
        )}

        {["Delivered", "Cancelled", "Refunded"].includes(order.status) && (
          <p className="text-sm text-slate-500">Bu sipariş için yapılacak işlem yok.</p>
        )}

        {cancellable.includes(order.status) && (
          <button
            disabled={busy}
            onClick={() => {
              if (window.confirm("Sipariş iptal edilsin mi? Stoklar geri eklenecek.")) act("cancel");
            }}
            className="mt-3 block text-sm text-red-700 hover:underline disabled:opacity-50"
          >
            Siparişi iptal et
          </button>
        )}
      </section>

      {/* Ürünler */}
      <section className="mb-6 overflow-x-auto rounded-lg border border-slate-200 bg-white">
        <table className="w-full text-left text-sm">
          <thead className="border-b border-slate-200 bg-slate-50 text-slate-600">
            <tr>
              <th className="px-4 py-3 font-medium">Ürün</th>
              <th className="px-4 py-3 font-medium">Barkod</th>
              <th className="px-4 py-3 text-right font-medium">Birim</th>
              <th className="px-4 py-3 text-right font-medium">Adet</th>
              <th className="px-4 py-3 text-right font-medium">Toplam</th>
            </tr>
          </thead>
          <tbody>
            {order.items.map((i) => (
              <tr key={i.productId} className="border-b border-slate-100 last:border-0">
                <td className="px-4 py-3">{i.productName}</td>
                <td className="px-4 py-3 text-slate-500">{i.barcode}</td>
                <td className="px-4 py-3 text-right">{formatPrice(i.unitPrice)}</td>
                <td className="px-4 py-3 text-right">{i.quantity}</td>
                <td className="px-4 py-3 text-right">{formatPrice(i.lineTotal)}</td>
              </tr>
            ))}
          </tbody>
        </table>
        <div className="space-y-1 border-t border-slate-200 px-4 py-3 text-right text-sm">
          <p>Ara toplam: {formatPrice(order.subTotal)}</p>
          <p>Kargo: {order.shippingCost === 0 ? "Ücretsiz" : formatPrice(order.shippingCost)}</p>
          <p className="font-semibold">Toplam: {formatPrice(order.total)}</p>
        </div>
      </section>

      {/* Teslimat */}
      <section className="rounded-lg border border-slate-200 bg-white p-4 text-sm">
        <h2 className="mb-2 font-medium text-slate-900">Teslimat</h2>
        <p>{order.shippingFullName} · {order.shippingPhone}</p>
        <p className="text-slate-600">{order.shippingAddress}, {order.shippingCity}</p>
        {order.trackingNumber && <p className="mt-2">Takip no: <span className="font-medium">{order.trackingNumber}</span></p>}
        <p className="mt-2 text-xs text-slate-400">Sipariş tarihi: {new Date(order.createdAt).toLocaleString("tr-TR")}</p>
      </section>
    </div>
  );
}