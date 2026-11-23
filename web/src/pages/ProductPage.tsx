import { useEffect, useState } from "react";
import { Link, useParams } from "react-router";
import type { ProductDetail } from "../types";
import { useCart } from "../cart/CartContext";
import { apiFetch } from "../auth/api";
import { useAuth } from "../auth/AuthContext";
import { formatPrice } from "../format";

export function ProductPage() {
  // Adresteki :slug kısmını oku. /urun/effaclar-duo-krem-40-ml → slug = "effaclar-duo-krem-40-ml"
  const { slug } = useParams();
  const { add } = useCart();
  const { user, loading } = useAuth();

  const [product, setProduct] = useState<ProductDetail | null>(null);
  const [notFound, setNotFound] = useState(false);

  useEffect(() => {
    if (loading) return; // Oturum yüklenmeden istek atma
    const controller = new AbortController();
    apiFetch(`/api/products/${slug}`, { signal: controller.signal })
      .then((res) => {
        if (res.status === 404) {
          setNotFound(true);
          return null;
        }
        return res.json();
      })
      .then((data) => data && setProduct(data))
      .catch(() => {});
    return () => controller.abort();
  }, [slug, user, loading]); // Başka ürüne geçilince VEYA kullanıcı değişince tekrar çek

  if (notFound) return <p>Ürün bulunamadı.</p>;
  if (!product) return <p>Yükleniyor...</p>;

  const isDealerView = product.dealerPrice !== null;

  return (
    <div>
      <Link to="/" className="text-sm text-slate-500">← Ürünlere dön</Link>

      <div className="mt-4 rounded-lg border border-slate-200 bg-white p-6">
        <p className="text-xs font-medium uppercase tracking-wide text-emerald-800">{product.brandName}</p>
        <h1 className="mt-1 text-2xl font-semibold text-slate-900">{product.name}</h1>
        <p className="mt-4 text-slate-700">{product.description}</p>

        {isDealerView ? (
          <div className="mt-6">
            <p className="text-sm text-slate-400 line-through">{formatPrice(product.retailPrice)}</p>
            <p className="text-2xl font-semibold text-emerald-800">{formatPrice(product.dealerPrice!)}</p>
            <p className="mt-1 text-sm text-slate-600">
              Bayi fiyatı · bu üründen en az <span className="font-medium">{product.minDealerQuantity} adet</span> sipariş verilebilir.
            </p>
          </div>
        ) : (
          <p className="mt-6 text-2xl font-semibold">{formatPrice(product.retailPrice)}</p>
        )}

        <button
          onClick={() => add(product.id)}
          disabled={!product.inStock}
          className="mt-6 rounded-md bg-emerald-800 px-5 py-2.5 text-sm font-medium text-white disabled:cursor-not-allowed disabled:bg-slate-300"
        >
          Sepete ekle
        </button>
        {!product.inStock && <p className="mt-1 text-sm text-red-600">Tükendi</p>}

        {product.regulatoryNumber && (
          <p className="mt-6 text-xs text-slate-400">ÜTS No: {product.regulatoryNumber}</p>
        )}
        {product.legalNotice && (
          <p className="mt-2 text-xs text-slate-500">{product.legalNotice}</p>
        )}
      </div>
    </div>
  );
}