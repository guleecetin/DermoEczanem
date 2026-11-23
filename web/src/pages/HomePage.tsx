import { useEffect, useState } from "react";
import type { PagedResult, Product } from "../types";
import { ProductCard } from "../components/ProductCard";
import { apiFetch } from "../auth/api";
import { useAuth } from "../auth/AuthContext";

export function HomePage() {
  const { user, loading } = useAuth();
  const [products, setProducts] = useState<Product[]>([]);

  useEffect(() => {
    if (loading) return; // Oturum geri yüklenmeden istek atma, yoksa token'sız gider
    const controller = new AbortController();
    // apiFetch: giriş yapılmışsa token'ı ekler → backend onaylı bayiye bayi fiyatını da döndürür
    apiFetch("/api/products", { signal: controller.signal })
      .then((res) => res.json())
      .then((data: PagedResult<Product>) => setProducts(data.items))
      .catch(() => {});
    return () => controller.abort();
  }, [user, loading]); // Kullanıcı değişince (giriş/çıkış) fiyatlar değişir → tekrar çek

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Ürünler</h1>
      <div className="grid grid-cols-2 gap-4 md:grid-cols-3 lg:grid-cols-4">
        {products.map((p) => (
          <ProductCard key={p.id} product={p} />
        ))}
      </div>
    </div>
  );
}