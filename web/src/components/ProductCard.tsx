import { Link } from "react-router";
import type { Product } from "../types";
import { formatPrice } from "../format";

type Props = {
  product: Product;
};

export function ProductCard({ product }: Props) {
  // dealerPrice sadece onaylı bayiye dolu gelir. Kural backend'de, burada sadece gösteriyoruz.
  const isDealerView = product.dealerPrice !== null;

  return (
    <Link to={`/urun/${product.slug}`} className="flex flex-col rounded-lg border border-slate-200 bg-white p-4">
      {/* Görsel yoksa marka adının baş harfi */}
      <div className="mb-4 flex aspect-square items-center justify-center rounded-md bg-slate-100 text-4xl font-semibold text-slate-400">
        {product.imageUrl ? (
          <img src={product.imageUrl} alt={product.name} className="h-full w-full object-contain" />
        ) : (
          product.brandName.charAt(0)
        )}
      </div>

      <p className="text-xs font-medium uppercase tracking-wide text-slate-500">{product.categoryName}</p>
      <p className="text-xs font-medium uppercase tracking-wide text-emerald-800">{product.brandName}</p>
      <h2 className="mt-1 line-clamp-2 text-sm font-medium text-slate-900">{product.name}</h2>

      <div className="mt-auto flex items-end justify-between pt-4">
        {isDealerView ? (
          <div>
            <p className="text-xs text-slate-400 line-through">{formatPrice(product.retailPrice)}</p>
            <p className="text-lg font-semibold text-emerald-800">{formatPrice(product.dealerPrice!)}</p>
            <p className="text-xs text-slate-500">Bayi · en az {product.minDealerQuantity} adet</p>
          </div>
        ) : (
          <span className="text-lg font-semibold text-slate-900">{formatPrice(product.retailPrice)}</span>
        )}
        {!product.inStock && (
          <span className="rounded bg-slate-100 px-2 py-1 text-xs text-red-600">Stokta yok</span>
        )}
      </div>
    </Link>
  );
}