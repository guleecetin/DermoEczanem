import { useEffect, useState } from "react";
import { apiFetch } from "../../auth/api";

// Backend'deki ProductImageDto
type ProductImage = { id: string; url: string; sortOrder: number };

const MAX_IMAGES = 8;             // Backend'deki Product.MaxImages
const MAX_BYTES = 5 * 1024 * 1024; // Backend'deki 5 MB sınırı (sadece erken uyarı)

export function ProductImagesManager({ productId }: { productId: string }) {
  const [images, setImages] = useState<ProductImage[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    apiFetch(`/api/admin/products/${productId}/images`)
      .then((r) => r.json())
      .then(setImages);
  }, [productId]);

  // Birden fazla dosya seçilebilir; sırayla tek tek yüklüyoruz
  const upload = async (files: FileList) => {
    setError(null);
    setBusy(true);
    try {
      for (const file of Array.from(files)) {
        if (file.size > MAX_BYTES) {
          setError(`${file.name}: en fazla 5 MB olabilir.`);
          continue;
        }
        const body = new FormData();
        body.append("file", file); // Content-Type yazmıyoruz, boundary'yi tarayıcı üretir
        const res = await apiFetch(`/api/admin/products/${productId}/images`, { method: "POST", body });
        const data = await res.json().catch(() => null);
        if (!res.ok) {
          setError(`${file.name}: ${data?.title ?? "yüklenemedi."}`);
          break; // Ör. 8 görsel sınırına gelindiyse diğerlerini denemeye gerek yok
        }
        setImages((prev) => [...prev, data]); // Yeni görseli listenin sonuna ekle
      }
    } finally {
      setBusy(false);
    }
  };

  const remove = async (imageId: string) => {
    if (!window.confirm("Görsel kaldırılsın mı?")) return;
    const res = await apiFetch(`/api/admin/products/${productId}/images/${imageId}`, { method: "DELETE" });
    if (res.ok) setImages((prev) => prev.filter((i) => i.id !== imageId));
    else setError("Görsel kaldırılamadı.");
  };

  return (
    <section className="mt-6 rounded-lg border border-slate-200 bg-white p-6">
      <div className="mb-4 flex items-center justify-between">
        <h2 className="font-medium text-slate-900">Görseller</h2>
        <span className="text-sm text-slate-500">{images.length} / {MAX_IMAGES}</span>
      </div>

      {error && <p className="mb-4 rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">{error}</p>}

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        {images.map((img, i) => (
          <div key={img.id} className="relative overflow-hidden rounded-md border border-slate-200">
            <img src={img.url} alt="" className="aspect-square w-full object-contain bg-slate-50" />
            {i === 0 && (
              <span className="absolute left-2 top-2 rounded bg-emerald-800 px-1.5 py-0.5 text-xs text-white">Kapak</span>
            )}
            <button
              type="button"
              onClick={() => remove(img.id)}
              className="absolute right-2 top-2 rounded bg-white/90 px-1.5 py-0.5 text-xs text-red-700 hover:bg-white"
            >
              Kaldır
            </button>
          </div>
        ))}

        {images.length < MAX_IMAGES && (
          <label className="flex aspect-square cursor-pointer flex-col items-center justify-center rounded-md border-2 border-dashed border-slate-300 text-sm text-slate-500 hover:border-emerald-700 hover:text-emerald-800">
            {busy ? "Yükleniyor..." : "+ Görsel ekle"}
            <span className="mt-1 text-xs text-slate-400">JPG, PNG, WebP · 5 MB</span>
            <input
              type="file"
              accept=".jpg,.jpeg,.png,.webp"
              multiple
              disabled={busy}
              className="hidden"
              onChange={(e) => {
                if (e.target.files?.length) upload(e.target.files);
                e.target.value = ""; // Aynı dosya tekrar seçilebilsin
              }}
            />
          </label>
        )}
      </div>
      <p className="mt-3 text-xs text-slate-400">İlk görsel vitrinde kapak olarak görünür.</p>
    </section>
  );
}