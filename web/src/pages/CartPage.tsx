import { useEffect, useState } from "react";
import { Link, useNavigate } from "react-router";
import { useCart } from "../cart/CartContext";
import { formatPrice } from "../format";
import type { CartQuote } from "../types";
import { apiFetch } from "../auth/api";


export function CartPage() {
  const { items, setQuantity, remove } = useCart();
  const [quote, setQuote] = useState<CartQuote | null>(null);
  const navigate = useNavigate();

  // Sepet her değiştiğinde (adet arttı, ürün silindi) fiyatları backend'den TEKRAR iste.
  useEffect(() => {
    if (items.length === 0) return;

    // Kullanıcı + butonuna hızlı hızlı basarsa birden fazla istek gider.
    // Yeni istek başlarken eskisini iptal ediyoruz ki geç gelen eski cevap ekranı bozmasın.
    const controller = new AbortController();

   apiFetch("/api/cart/quote", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ items }), // Sadece productId ve quantity. Fiyat göndermiyoruz.
      signal: controller.signal,
    })
      .then((res) => res.json())
      .then((data: CartQuote) => setQuote(data))
      .catch(() => {}); // İptal edilen istek hata fırlatır, onu yok sayıyoruz

    return () => controller.abort(); // "Temizlik": bir sonraki çalışmadan önce bunu yap
  }, [items]);

  if (items.length === 0) {
    return (
      <div>
        <h1 className="mb-4 text-2xl font-semibold text-slate-900">Sepetim</h1>
        <p className="text-slate-600">Sepetiniz boş.</p>
        <Link to="/" className="mt-4 inline-block text-emerald-800">Alışverişe başla →</Link>
      </div>
    );
  }

  if (!quote) return <p>Yükleniyor...</p>;

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Sepetim</h1>

      <div className="grid gap-6 lg:grid-cols-3">
        {/* Sol: ürünler */}
        <ul className="space-y-3 lg:col-span-2">
          {quote.lines.map((line) => (
            <li key={line.productId} className="flex flex-wrap items-center gap-4 rounded-lg border border-slate-200 bg-white p-4">
              <div className="min-w-0 flex-1">
                <Link to={`/urun/${line.slug}`} className="font-medium text-slate-900">{line.name}</Link>
                <p className="text-sm text-slate-500">{formatPrice(line.unitPrice)}</p>
                {line.problem && <p className="mt-1 text-sm text-red-600">{line.problem}</p>}
              </div>

              <div className="flex items-center gap-2">
                <button onClick={() => setQuantity(line.productId, line.quantity - 1)} className="h-8 w-8 rounded border border-slate-200">−</button>
                <span className="w-8 text-center tabular-nums">{line.quantity}</span>
                <button onClick={() => setQuantity(line.productId, line.quantity + 1)} className="h-8 w-8 rounded border border-slate-200">+</button>
              </div>

              <p className="w-24 text-right font-medium tabular-nums">{formatPrice(line.lineTotal)}</p>
              <button onClick={() => remove(line.productId)} className="text-sm text-slate-400 hover:text-red-600">Sil</button>
            </li>
          ))}
        </ul>

        {/* Sağ: özet */}
        <aside className="h-fit rounded-lg border border-slate-200 bg-white p-4">
          <div className="flex justify-between text-sm text-slate-600">
            <span>Ara toplam</span>
            <span className="tabular-nums">{formatPrice(quote.subTotal)}</span>
          </div>
          <div className="mt-2 flex justify-between text-sm text-slate-600">
            <span>Kargo</span>
            <span className="tabular-nums">{quote.shippingCost === 0 ? "Ücretsiz" : formatPrice(quote.shippingCost)}</span>
          </div>
          <div className="mt-4 flex justify-between border-t border-slate-200 pt-4 font-semibold text-slate-900">
            <span>Toplam</span>
            <span className="tabular-nums">{formatPrice(quote.total)}</span>
          </div>

          <button
            onClick={() => navigate("/odeme")}
            disabled={!quote.canCheckout}
            className="mt-4 w-full rounded-md bg-emerald-800 py-2.5 text-sm font-medium text-white disabled:cursor-not-allowed disabled:bg-slate-300"
          >
            Siparişi tamamla
          </button>
          {!quote.canCheckout && (
            <p className="mt-2 text-xs text-red-600">Sepetinizdeki uyarıları düzeltin.</p>
          )}
        </aside>
      </div>
    </div>
  );
}