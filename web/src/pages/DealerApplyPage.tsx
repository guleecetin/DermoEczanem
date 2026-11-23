import { useEffect, useState, type FormEvent } from "react";
import { Navigate } from "react-router";
import { apiFetch } from "../auth/api";
import { useAuth } from "../auth/AuthContext";

// Backend'deki DealerDto record'u (bize lazım olan alanlar)
type Dealer = {
  companyName: string;
  taxNumber: string;
  status: "Pending" | "Approved" | "Rejected" | "Suspended";
  hasDocument: boolean;
  rejectionReason: string | null;
};

const MAX_BYTES = 5 * 1024 * 1024; // Backend'deki sınırın aynısı (sadece kullanıcıya erken uyarı)

export function DealerApplyPage() {
  const { user, loading } = useAuth();
  // undefined = henüz bilmiyoruz, null = başvuru yok, Dealer = başvuru var
  const [dealer, setDealer] = useState<Dealer | null | undefined>(undefined);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const [form, setForm] = useState({ companyName: "", taxNumber: "", taxOffice: "", phone: "", address: "" });
  const [file, setFile] = useState<File | null>(null);

  const loadDealer = async () => {
    const res = await apiFetch("/api/dealers/me");
    setDealer(res.status === 404 ? null : await res.json()); // 404 = "başvurun yok", hata değil
  };

  useEffect(() => {
    if (user) loadDealer();
  }, [user]);

  if (loading) return <p>Yükleniyor...</p>;
  if (!user) return <Navigate to="/giris?next=/bayi-basvuru" replace />;
  if (dealer === undefined) return <p>Yükleniyor...</p>;

  // Tek bir onChange ile beş input: input'un id'si = form'daki alan adı
  const update = (e: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) =>
    setForm({ ...form, [e.target.id]: e.target.value });

  // 1. ADIM: firma bilgileri → JSON
  const apply = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      const res = await apiFetch("/api/dealers/apply", { method: "POST", body: JSON.stringify(form) });
      const data = await res.json().catch(() => null);
      if (!res.ok) return setError(data?.title ?? "Başvuru gönderilemedi.");
      setDealer(data);
    } finally {
      setBusy(false);
    }
  };

  // 2. ADIM: belge → FormData (multipart/form-data)
  const upload = async (e: FormEvent) => {
    e.preventDefault();
    if (!file) return;
    if (file.size > MAX_BYTES) return setError("Dosya en fazla 5 MB olabilir."); // Sunucuya boşuna 20 MB göndermeyelim

    setError(null);
    setBusy(true);
    try {
      const body = new FormData();
      body.append("file", file); // "file" = backend'deki IFormFile parametresinin adı
      // Content-Type YAZMIYORUZ: boundary'yi tarayıcı üretir. apiFetch de string olmadığı için eklemez.
      const res = await apiFetch("/api/dealers/me/document", { method: "POST", body });
      if (!res.ok) {
        const data = await res.json().catch(() => null);
        return setError(data?.title ?? "Belge yüklenemedi.");
      }
      setFile(null);
      await loadDealer(); // 204 No Content döner, güncel durumu tekrar çekiyoruz
    } finally {
      setBusy(false);
    }
  };

  const input = "mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm";
  const errorBox = error && <p className="rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">{error}</p>;

  // ---- Durum 1: başvuru yok → firma formu ----
  if (dealer === null) {
    return (
      <div className="mx-auto max-w-lg">
        <h1 className="mb-2 text-2xl font-semibold text-slate-900">Bayi başvurusu</h1>
        <p className="mb-6 text-sm text-slate-600">
          Onaylandıktan sonra bayi fiyatlarını görür ve toplu sipariş verebilirsin. Önce firma bilgilerini, sonra vergi levhanı göndereceksin.
        </p>

        <form onSubmit={apply} className="space-y-4 rounded-lg border border-slate-200 bg-white p-6">
          {errorBox}
          <label className="block text-sm text-slate-700">
            Firma ünvanı
            <input id="companyName" required maxLength={200} value={form.companyName} onChange={update} className={input} />
          </label>
          <div className="grid gap-4 sm:grid-cols-2">
            <label className="block text-sm text-slate-700">
              Vergi no / TC kimlik no
              <input id="taxNumber" required inputMode="numeric" pattern="\d{10,11}" title="10 veya 11 haneli rakam"
                value={form.taxNumber} onChange={update} className={input} />
            </label>
            <label className="block text-sm text-slate-700">
              Vergi dairesi
              <input id="taxOffice" required maxLength={100} value={form.taxOffice} onChange={update} className={input} />
            </label>
          </div>
          <label className="block text-sm text-slate-700">
            Telefon
            <input id="phone" type="tel" required maxLength={20} autoComplete="tel" value={form.phone} onChange={update} className={input} />
          </label>
          <label className="block text-sm text-slate-700">
            Adres
            <textarea id="address" required maxLength={500} rows={3} value={form.address} onChange={update} className={input} />
          </label>
          <button disabled={busy} className="w-full rounded-md bg-emerald-800 py-2.5 text-sm font-medium text-white disabled:bg-slate-300">
            {busy ? "Gönderiliyor..." : "Devam et"}
          </button>
        </form>
      </div>
    );
  }

  // ---- Durum 2: başvuru var → duruma göre ----
  const canUpload = dealer.status === "Pending" || dealer.status === "Rejected"; // Backend kuralı: AttachDocument

  return (
    <div className="mx-auto max-w-lg space-y-4">
      <h1 className="text-2xl font-semibold text-slate-900">Bayi başvurusu</h1>

      <div className="rounded-lg border border-slate-200 bg-white p-6">
        <p className="font-medium text-slate-900">{dealer.companyName}</p>
        <p className="text-sm text-slate-500">VKN {dealer.taxNumber}</p>

        <div className="mt-4 text-sm">
          {dealer.status === "Approved" && (
            <p className="rounded-md bg-emerald-50 px-3 py-2 text-emerald-800">
              Başvurun onaylandı. Ürünlerde artık bayi fiyatlarını görüyorsun.
            </p>
          )}
          {dealer.status === "Suspended" && (
            <p className="rounded-md bg-amber-50 px-3 py-2 text-amber-800">
              Bayi hesabın askıya alındı. Bilgi için bizimle iletişime geç.
            </p>
          )}
          {dealer.status === "Rejected" && (
            <p className="rounded-md bg-red-50 px-3 py-2 text-red-700">
              Başvurun reddedildi: {dealer.rejectionReason}. Yeni belge yüklersen başvurun tekrar incelenir.
            </p>
          )}
          {dealer.status === "Pending" &&
            (dealer.hasDocument ? (
              <p className="rounded-md bg-sky-50 px-3 py-2 text-sky-800">
                Belgen alındı, başvurun inceleniyor. Onaylanınca bayi fiyatlarını göreceksin.
              </p>
            ) : (
              <p className="rounded-md bg-amber-50 px-3 py-2 text-amber-800">
                Son adım: vergi levhanı yükle. Belge olmadan başvuru incelenemez.
              </p>
            ))}
        </div>
      </div>

      {canUpload && (
        <form onSubmit={upload} className="space-y-3 rounded-lg border border-slate-200 bg-white p-6">
          {errorBox}
          <label className="block text-sm text-slate-700">
            {dealer.hasDocument ? "Belgeyi değiştir" : "Vergi levhası"} (PDF, JPG veya PNG, en fazla 5 MB)
            <input
              type="file"
              required
              accept=".pdf,.jpg,.jpeg,.png"
              onChange={(e) => setFile(e.target.files?.[0] ?? null)}
              className="mt-2 block w-full text-sm file:mr-3 file:rounded-md file:border-0 file:bg-slate-100 file:px-3 file:py-2"
            />
          </label>
          <button disabled={busy || !file} className="w-full rounded-md bg-emerald-800 py-2.5 text-sm font-medium text-white disabled:bg-slate-300">
            {busy ? "Yükleniyor..." : "Belgeyi gönder"}
          </button>
        </form>
      )}
    </div>
  );
}