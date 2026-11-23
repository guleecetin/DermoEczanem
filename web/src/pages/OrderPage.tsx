import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import { apiFetch } from "../auth/api";
import { formatPrice } from "../format";
import type { OrderDto } from "../types";

// Backend'deki OrderStatus enum'unun Türkçe karşılıkları
const statusLabels: Record<string, string> = {
  PendingPayment: "Ödeme bekleniyor",
  Paid: "Ödendi",
  Preparing: "Hazırlanıyor",
  Shipped: "Kargoda",
  Delivered: "Teslim edildi",
  Cancelled: "İptal edildi",
  Refunded: "İade edildi",
};

export function OrderPage() {
  const { orderNumber } = useParams();
  const [order, setOrder] = useState<OrderDto | null>(null);
  const [notFound, setNotFound] = useState(false);

  useEffect(() => {
    apiFetch(`/api/orders/${orderNumber}`).then(async (res) => {
      if (!res.ok) {
        setNotFound(true);
        return;
      }
      setOrder(await res.json());
    });
  }, [orderNumber]);

  if (notFound) return <p>Sipariş bulunamadı.</p>;
  if (!order) return <p>Yükleniyor...</p>;

  return (
    <div className="mx-auto max-w-xl rounded-lg border border-slate-200 bg-white p-6">
      <p className="text-sm font-medium text-emerald-800">Siparişiniz alındı</p>
      <h1 className="mt-1 text-2xl font-semibold text-slate-900">{order.orderNumber}</h1>
      <p className="mt-1 text-sm text-slate-500">Durum: {statusLabels[order.status] ?? order.status}</p>

      <ul className="mt-6 space-y-2">
        {order.items.map((i) => (
          <li key={i.productId} className="flex justify-between gap-2 text-sm">
            <span className="min-w-0 truncate">{i.quantity} × {i.productName}</span>
            <span className="tabular-nums">{formatPrice(i.lineTotal)}</span>
          </li>
        ))}
      </ul>

      <div className="mt-4 flex justify-between border-t border-slate-200 pt-4 font-semibold">
        <span>Toplam</span>
        <span className="tabular-nums">{formatPrice(order.total)}</span>
      </div>

      <p className="mt-6 text-sm text-slate-600">
        Teslimat: {order.shippingFullName}, {order.shippingAddress} / {order.shippingCity}
      </p>

      <Link to="/" className="mt-6 inline-block text-sm text-emerald-800">Alışverişe devam et →</Link>
    </div>
  );
}