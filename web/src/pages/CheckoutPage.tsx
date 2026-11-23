import { useEffect, useState, type FormEvent } from "react";
import { Navigate } from "react-router";
import { apiFetch } from "../auth/api";
import { useAuth } from "../auth/AuthContext";
import { useCart } from "../cart/CartContext";
import { formatPrice } from "../format";
import type { CartQuote, OrderDto } from "../types";

export function CheckoutPage() {
  const { user, loading } = useAuth();
  const { items, clear } = useCart();

  // Sayfa açılınca BİR KEZ üretilir, sayfada kaldıkça değişmez. Çift tıklamada aynı anahtar gider.
  const [idempotencyKey] = useState(() => crypto.randomUUID());

  const [quote, setQuote] = useState<CartQuote | null>(null);
  const [form, setForm] = useState({ fullName: user?.fullName ?? "", phone: "", address: "", city: "" });
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [placedOrderNumber, setPlacedOrderNumber] = useState<string | null>(null);

  // Özet için fiyatları yine backend'den al
  useEffect(() => {
    if (!user || items.length === 0) return;
    apiFetch("/api/cart/quote", { method: "POST", body: JSON.stringify({ items }) })
      .then((res) => res.json())
      .then((data: CartQuote) => setQuote(data));
  }, [user, items]);

  // Bütün hook'lar YUKARIDA. return'ler bunların altında.
  if (loading) return <p>Yükleniyor...</p>;
  if (!user) return <Navigate to="/giris?next=/odeme" replace />;

  // Sipariş oluştuysa sepetin boş olmasının sebebi bu: sepete değil, siparişe git.
  if (placedOrderNumber) return <Navigate to={`/siparis/${placedOrderNumber}`} replace />;
  if (items.length === 0) return <Navigate to="/sepet" replace />;

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);

    const res = await apiFetch("/api/orders", {
      method: "POST",
      headers: { "Idempotency-Key": idempotencyKey },
      body: JSON.stringify({ items, ...form }), // Fiyat YOK: sadece ürün, adet ve adres
    });
    const data = await res.json().catch(() => null);
    setBusy(false);

    if (!res.ok) {
      setError(data?.title ?? data?.detail ?? "Sipariş oluşturulamadı.");
      return;
    }

    const order = data as OrderDto;
    clear();
    setPlacedOrderNumber(order.orderNumber);
  };

  const field = (name: keyof typeof form, label: string, type = "text") => (
    <label className="block text-sm text-slate-700">
      {label}
      <input
        id={name}
        type={type}
        required
        value={form[name]}
        onChange={(e) => setForm({ ...form, [name]: e.target.value })}
        className="mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
      />
    </label>
  );

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Teslimat bilgileri</h1>

      <form onSubmit={onSubmit} className="grid gap-6 lg:grid-cols-3">
        <div className="space-y-4 rounded-lg border border-slate-200 bg-white p-6 lg:col-span-2">
          {field("fullName", "Ad soyad")}
          {field("phone", "Telefon", "tel")}
          {field("address", "Adres")}
          {field("city", "Şehir")}
        </div>

        <aside className="h-fit rounded-lg border border-slate-200 bg-white p-4">
          {quote ? (
            <>
              {quote.lines.map((l) => (
                <div key={l.productId} className="flex justify-between gap-2 text-sm text-slate-600">
                  <span className="min-w-0 truncate">
                    {l.quantity} × {l.name}
                  </span>
                  <span className="tabular-nums">{formatPrice(l.lineTotal)}</span>
                </div>
              ))}
              <div className="mt-4 flex justify-between border-t border-slate-200 pt-4 font-semibold">
                <span>Toplam</span>
                <span className="tabular-nums">{formatPrice(quote.total)}</span>
              </div>
            </>
          ) : (
            <p className="text-sm text-slate-500">Hesaplanıyor...</p>
          )}

          {error && <p className="mt-3 text-sm text-red-600">{error}</p>}

          <button
            disabled={busy || !quote?.canCheckout}
            className="mt-4 w-full rounded-md bg-emerald-800 py-2.5 text-sm font-medium text-white disabled:bg-slate-300"
          >
            {busy ? "Gönderiliyor..." : "Siparişi ver"}
          </button>
        </aside>
      </form>
    </div>
  );
}