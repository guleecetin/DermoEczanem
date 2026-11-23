import { useEffect, useState } from "react";
import { Link } from "react-router";
import { apiFetch } from "../../auth/api";

type Counts = { pendingDealers: number; awaitingPayment: number; toPrepare: number };

// Sadece toplam sayıyı istiyoruz: pageSize=1 ile tek kayıt çekip totalCount'a bakıyoruz.
async function count(path: string): Promise<number | null> {
  const res = await apiFetch(path);
  if (!res.ok) return null;
  const data = await res.json();
  return data.totalCount;
}

export function AdminHomePage() {
  const [counts, setCounts] = useState<Counts | null>(null);
  const [forbidden, setForbidden] = useState(false);

  useEffect(() => {
    Promise.all([
      count("/api/admin/dealers?status=Pending&pageSize=1"),
      count("/api/admin/orders?status=PendingPayment&pageSize=1"),
      count("/api/admin/orders?status=Paid&pageSize=1"),
    ]).then(([pendingDealers, awaitingPayment, toPrepare]) => {
      if (pendingDealers === null || awaitingPayment === null || toPrepare === null) {
        setForbidden(true);
        return;
      }
      setCounts({ pendingDealers, awaitingPayment, toPrepare });
    });
  }, []);

  if (forbidden) {
    return (
      <p className="text-slate-600">
        Admin verilerine erişilemedi. Admin hesabıyla <strong>2FA kodunu girerek</strong> giriş yaptığından emin ol.
      </p>
    );
  }
  if (!counts) return <p>Yükleniyor...</p>;

  const cards = [
    { label: "Onay bekleyen bayi", value: counts.pendingDealers, to: "/admin/bayiler" },
    { label: "Ödeme bekleyen sipariş", value: counts.awaitingPayment, to: "/admin/siparisler" },
    { label: "Hazırlanacak sipariş", value: counts.toPrepare, to: "/admin/siparisler" },
  ];

  return (
    <div>
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Özet</h1>
      <div className="grid gap-4 sm:grid-cols-3">
        {cards.map((c) => (
          <Link key={c.label} to={c.to} className="rounded-lg border border-slate-200 bg-white p-4 hover:border-emerald-700">
            <p className="text-sm text-slate-500">{c.label}</p>
            <p className="mt-2 text-3xl font-semibold tabular-nums text-slate-900">{c.value}</p>
          </Link>
        ))}
      </div>
    </div>
  );
}