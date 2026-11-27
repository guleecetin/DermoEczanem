import { useEffect, useState, type ChangeEvent, type FormEvent } from "react";
import { useNavigate, useParams } from "react-router";
import { apiFetch } from "../../auth/api";
import { ProductImagesManager } from "./ProductImagesManager";

type Option = { id: string; name: string };
type CategoryNode = { id: string; name: string; children: CategoryNode[] };

// Backend'deki ProductType enum'u. İlaç yok, çünkü backend'de de yok.
const productTypes = [
  { value: "Dermocosmetic", label: "Dermokozmetik" },
  { value: "Cosmetic", label: "Kozmetik" },
  { value: "FoodSupplement", label: "Takviye edici gıda" },
  { value: "PersonalCare", label: "Kişisel bakım" },
  { value: "BabyCare", label: "Bebek bakım" },
];

// Bu tiplerde ÜTS / bakanlık kayıt numarası zorunlu (backend de kontrol ediyor, burada sadece kullanıcıyı uyarıyoruz)
const needsRegulatoryNumber = (type: string) => ["Dermocosmetic", "Cosmetic", "FoodSupplement"].includes(type);

// Kategori ağacını açılır listeye çevir: "Cilt Bakımı", "— Yüz Bakımı"
function flatten(nodes: CategoryNode[], depth = 0): Option[] {
  return nodes.flatMap((n) => [
    { id: n.id, name: `${"— ".repeat(depth)}${n.name}` },
    ...flatten(n.children, depth + 1),
  ]);
}

const emptyForm = {
  name: "",
  description: "",
  barcode: "",
  type: "Dermocosmetic",
  regulatoryNumber: "",
  retailPrice: "",
  dealerPrice: "",
  minDealerQuantity: "1",
  stock: "0",
  brandId: "",
  categoryId: "",
  tags: "",
  isActive: true,
};

export function AdminProductFormPage() {
  const { id } = useParams();
  const isEdit = Boolean(id);
  const navigate = useNavigate();

  const [form, setForm] = useState(emptyForm);
  const [brands, setBrands] = useState<Option[]>([]);
  const [categories, setCategories] = useState<Option[]>([]);
  const [loading, setLoading] = useState(isEdit);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  // Açılır listeler için markalar ve kategoriler
  useEffect(() => {
    apiFetch("/api/brands").then((r) => r.json()).then(setBrands);
    apiFetch("/api/categories").then((r) => r.json()).then((tree: CategoryNode[]) => setCategories(flatten(tree)));
  }, []);

  // Düzenleme modundaysak ürünü çekip formu doldur
  useEffect(() => {
    if (!id) return;
    setLoading(true);
    apiFetch(`/api/admin/products/${id}`)
      .then((r) => r.json())
      .then((p) => {
        setForm({
          name: p.name,
          description: p.description,
          barcode: p.barcode,
          type: p.type,
          regulatoryNumber: p.regulatoryNumber ?? "",
          retailPrice: String(p.retailPrice),
          dealerPrice: String(p.dealerPrice),
          minDealerQuantity: String(p.minDealerQuantity),
          stock: String(p.stock),
          brandId: p.brandId,
          categoryId: p.categoryId,
          tags: p.tags.join(", "),
          isActive: p.isActive,
        });
        setLoading(false);
      });
  }, [id]);

  if (loading) return <p>Yükleniyor...</p>;

  // Her input için aynı onChange'i tekrar yazmamak için küçük yardımcı
  const set = (field: keyof typeof form) =>
    (e: ChangeEvent<HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement>) =>
      setForm({ ...form, [field]: e.target.value });

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);

    // Formdaki yazıları backend'in beklediği tiplere çevir (fiyat sayı, etiketler dizi)
    const body = {
      name: form.name,
      description: form.description,
      barcode: form.barcode,
      type: form.type,
      regulatoryNumber: form.regulatoryNumber || null,
      retailPrice: Number(form.retailPrice),
      dealerPrice: Number(form.dealerPrice),
      minDealerQuantity: Number(form.minDealerQuantity),
      stock: Number(form.stock),
      brandId: form.brandId,
      categoryId: form.categoryId,
      tags: form.tags.split(",").map((t) => t.trim()).filter(Boolean),
      isActive: form.isActive,
    };

    const res = await apiFetch(isEdit ? `/api/admin/products/${id}` : "/api/admin/products", {
      method: isEdit ? "PUT" : "POST",
      body: JSON.stringify(body),
    });
    setBusy(false);

    const data = await res.json().catch(() => null);
    if (!res.ok) {
      // Backend'in iş kuralı mesajları (ör. "Fiyat 0 olamaz") direkt buraya geliyor
      setError(data?.title ?? "Kaydedilemedi.");
      return;
    }

    // Yeni ürün: görsel eklenebilsin diye düzenleme sayfasına git (görsel yüklemek için ürün id'si lazım)
    if (!isEdit) navigate(`/admin/urunler/${data.id}`, { replace: true });
    else navigate("/admin/urunler");
  };

  const onDelete = async () => {
    if (!window.confirm("Bu ürün silinsin mi? Eski siparişler etkilenmez.")) return;
    const res = await apiFetch(`/api/admin/products/${id}`, { method: "DELETE" });
    if (res.ok) navigate("/admin/urunler");
    else setError("Ürün silinemedi.");
  };

  const input = "mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm";
  const label = "block text-sm text-slate-700";

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">{isEdit ? "Ürünü düzenle" : "Yeni ürün"}</h1>

      <form onSubmit={onSubmit} className="space-y-6 rounded-lg border border-slate-200 bg-white p-6">
        {/* Temel bilgiler */}
        <div className="grid gap-4 sm:grid-cols-2">
          <label className={`${label} sm:col-span-2`}>
            Ürün adı
            <input id="name" required value={form.name} onChange={set("name")} className={input} />
          </label>
          <label className={`${label} sm:col-span-2`}>
            Açıklama
            <textarea id="description" required rows={4} value={form.description} onChange={set("description")} className={input} />
          </label>
          <label className={label}>
            Marka
            <select id="brandId" required value={form.brandId} onChange={set("brandId")} className={input}>
              <option value="">Seçin</option>
              {brands.map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          </label>
          <label className={label}>
            Kategori
            <select id="categoryId" required value={form.categoryId} onChange={set("categoryId")} className={input}>
              <option value="">Seçin</option>
              {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </label>
        </div>

        {/* Yasal bilgiler */}
        <div className="grid gap-4 sm:grid-cols-3">
          <label className={label}>
            Ürün tipi
            <select id="type" value={form.type} onChange={set("type")} className={input}>
              {productTypes.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
            </select>
          </label>
          <label className={label}>
            Barkod
            <input id="barcode" required inputMode="numeric" value={form.barcode} onChange={set("barcode")} className={input} />
          </label>
          <label className={label}>
            ÜTS / kayıt no {needsRegulatoryNumber(form.type) && <span className="text-red-600">*</span>}
            <input id="regulatoryNumber" value={form.regulatoryNumber} onChange={set("regulatoryNumber")} className={input} />
          </label>
        </div>

        {/* Fiyat ve stok */}
        <div className="grid gap-4 sm:grid-cols-4">
          <label className={label}>
            Perakende fiyat (TL)
            <input id="retailPrice" type="number" step="0.01" min="0" required value={form.retailPrice} onChange={set("retailPrice")} className={input} />
          </label>
          <label className={label}>
            Bayi fiyatı (TL)
            <input id="dealerPrice" type="number" step="0.01" min="0" required value={form.dealerPrice} onChange={set("dealerPrice")} className={input} />
          </label>
          <label className={label}>
            Bayi min. adet
            <input id="minDealerQuantity" type="number" min="1" required value={form.minDealerQuantity} onChange={set("minDealerQuantity")} className={input} />
          </label>
          <label className={label}>
            Stok
            <input id="stock" type="number" min="0" required value={form.stock} onChange={set("stock")} className={input} />
          </label>
        </div>

        <label className={label}>
          Etiketler (virgülle ayır, ör. kuru-cilt, spf50)
          <input id="tags" value={form.tags} onChange={set("tags")} className={input} />
        </label>

        <label className="flex items-center gap-2 text-sm text-slate-700">
          <input id="isActive" type="checkbox" checked={form.isActive} onChange={(e) => setForm({ ...form, isActive: e.target.checked })} />
          Satışta (işaretli değilse vitrinde görünmez)
        </label>

        {error && <p className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">{error}</p>}

        <div className="flex flex-wrap items-center gap-3">
          <button disabled={busy} className="rounded-md bg-emerald-800 px-5 py-2.5 text-sm font-medium text-white disabled:bg-slate-300">
            {busy ? "Kaydediliyor..." : isEdit ? "Kaydet" : "Kaydet ve görsel ekle"}
          </button>
          <button type="button" onClick={() => navigate("/admin/urunler")} className="text-sm text-slate-600">
            Vazgeç
          </button>
          {isEdit && (
            <button type="button" onClick={onDelete} className="ml-auto text-sm text-red-600">
              Ürünü sil
            </button>
          )}
        </div>
      </form>

      {/* Görseller sadece kayıtlı üründe: yükleme adresinde ürün id'si var */}
      {isEdit && id && <ProductImagesManager productId={id} />}
    </div>
  );
}