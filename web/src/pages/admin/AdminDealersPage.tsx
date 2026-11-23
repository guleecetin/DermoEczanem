import { useEffect, useState } from "react";
import { apiFetch } from "../../auth/api";

type Dealer = {
  id: string;
  companyName: string;
  taxNumber: string;
  taxOffice: string;
  phone: string;
  address: string;
  status: string;
  hasDocument: boolean;
  createdAt: string;
  rejectionReason: string | null;
};

// Backend'deki DealerStatus enum'u
const tabs = [
  { value: "Pending", label: "Onay bekleyen" },
  { value: "Approved", label: "Onaylı" },
  { value: "Suspended", label: "Askıda" },
  { value: "Rejected", label: "Reddedilen" },
];

export function AdminDealersPage() {
  const [status, setStatus] = useState("Pending");
  const [dealers, setDealers] = useState<Dealer[] | null>(null);
  const [reload, setReload] = useState(0); // Bir işlemden sonra listeyi yenilemek için sayaç
  const [error, setError] = useState<string | null>(null);
  const [rejectingId, setRejectingId] = useState<string | null>(null);
  const [reason, setReason] = useState("");

  useEffect(() => {
    apiFetch(`/api/admin/dealers?status=${status}&pageSize=50`)
      .then((r) => r.json())
      .then((data) => setDealers(data.items));
  }, [status, reload]); // Sekme değişince veya bir işlem yapılınca tekrar çek

  // Onayla / reddet / askıya al / tekrar aktif et: hepsi aynı kalıp
  const act = async (id: string, action: string, body?: object) => {
    setError(null);
    const res = await apiFetch(`/api/admin/dealers/${id}/${action}`, {
      method: "POST",
      body: body ? JSON.stringify(body) : undefined,
    });
    if (!res.ok) {
      // Backend'deki durum makinesi kuralları (ör. "Belge yüklenmeden bayi onaylanamaz") buraya gelir
      const data = await res.json().catch(() => null);
      setError(data?.title ?? "İşlem yapılamadı.");
      return;
    }
    setRejectingId(null);
    setReason("");
    setReload((n) => n + 1);
  };

  // Belge admin token'ı istiyor. Normal bir <a href> token göndermez (401 olur).
  // O yüzden dosyayı apiFetch ile token'la indirip tarayıcıda açıyoruz.
  const openDocument = async (id: string) => {
    const win = window.open("", "_blank"); // Pencereyi tıklama anında aç, yoksa tarayıcı açılır pencereyi engelleyebilir
    const res = await apiFetch(`/api/admin/dealers/${id}/document`);
    if (!res.ok || !win) {
      win?.close();
      setError("Belge açılamadı.");
      return;
    }
    const blob = await res.blob();
    const url = URL.createObjectURL(blob); // Bellekteki dosya için geçici bir adres
    win.location.href = url;
    setTimeout(() => URL.revokeObjectURL(url), 60_000); // Bir dakika sonra belleği temizle
  };

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Bayiler</h1>

      {/* Durum sekmeleri */}
      <div className="mb-4 flex flex-wrap gap-2">
        {tabs.map((t) => (
          <button
            key={t.value}
            onClick={() => setStatus(t.value)}
            className={`rounded-md px-3 py-1.5 text-sm ${
              status === t.value ? "bg-emerald-800 text-white" : "border border-slate-300 text-slate-700"
            }`}
          >
            {t.label}
          </button>
        ))}
      </div>

      {error && <p className="mb-4 rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">{error}</p>}

      {!dealers ? (
        <p>Yükleniyor...</p>
      ) : dealers.length === 0 ? (
        <p className="text-slate-600">Bu durumda bayi yok.</p>
      ) : (
        <ul className="space-y-3">
          {dealers.map((d) => (
            <li key={d.id} className="rounded-lg border border-slate-200 bg-white p-4">
              <div className="flex flex-wrap items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="font-medium text-slate-900">{d.companyName}</p>
                  <p className="text-sm text-slate-500">VKN {d.taxNumber} · {d.taxOffice} VD · {d.phone}</p>
                  <p className="text-sm text-slate-500">{d.address}</p>
                  <p className="mt-1 text-xs text-slate-400">
                    Başvuru: {new Date(d.createdAt).toLocaleDateString("tr-TR")}
                  </p>
                  {d.rejectionReason && <p className="mt-1 text-sm text-red-600">Red sebebi: {d.rejectionReason}</p>}
                </div>

                {/* Duruma göre butonlar */}
                <div className="flex flex-wrap items-center gap-2 text-sm">
                  {d.hasDocument ? (
                    <button onClick={() => openDocument(d.id)} className="rounded-md border border-slate-300 px-3 py-1.5">
                      Belgeyi aç
                    </button>
                  ) : (
                    <span className="text-slate-400">Belge yok</span>
                  )}

                  {d.status === "Pending" && (
                    <>
                      <button onClick={() => act(d.id, "approve")} className="rounded-md bg-emerald-800 px-3 py-1.5 text-white">
                        Onayla
                      </button>
                      <button onClick={() => setRejectingId(d.id)} className="rounded-md border border-red-300 px-3 py-1.5 text-red-700">
                        Reddet
                      </button>
                    </>
                  )}
                  {d.status === "Approved" && (
                    <button onClick={() => act(d.id, "suspend")} className="rounded-md border border-amber-400 px-3 py-1.5 text-amber-800">
                      Askıya al
                    </button>
                  )}
                  {d.status === "Suspended" && (
                    <button onClick={() => act(d.id, "reactivate")} className="rounded-md bg-emerald-800 px-3 py-1.5 text-white">
                      Tekrar aktif et
                    </button>
                  )}
                </div>
              </div>

              {/* Red sebebi kutusu: sadece "Reddet"e basılan kartta açılır */}
              {rejectingId === d.id && (
                <form
                  onSubmit={(e) => {
                    e.preventDefault();
                    act(d.id, "reject", { reason });
                  }}
                  className="mt-3 flex flex-wrap gap-2"
                >
                  <input
                    id="reason"
                    required
                    value={reason}
                    onChange={(e) => setReason(e.target.value)}
                    placeholder="Red sebebi (bayiye gösterilecek)"
                    className="min-w-0 flex-1 rounded-md border border-slate-300 px-3 py-2 text-sm"
                  />
                  <button className="rounded-md bg-red-700 px-3 py-2 text-sm text-white">Reddet</button>
                  <button type="button" onClick={() => setRejectingId(null)} className="px-3 py-2 text-sm text-slate-600">
                    Vazgeç
                  </button>
                </form>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}