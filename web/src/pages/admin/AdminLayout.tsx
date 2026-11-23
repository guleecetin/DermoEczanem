import { NavLink, Outlet } from "react-router";

const linkClass = ({ isActive }: { isActive: boolean }) =>
  `block rounded-md px-3 py-2 text-sm ${isActive ? "bg-emerald-50 font-medium text-emerald-900" : "text-slate-600 hover:bg-slate-100"}`;

export function AdminLayout() {
  return (
    <div className="grid gap-6 md:grid-cols-[200px_minmax(0,1fr)]">
      <nav className="h-fit space-y-1 rounded-lg border border-slate-200 bg-white p-2">
        <NavLink to="/admin" end className={linkClass}>Özet</NavLink>
        <NavLink to="/admin/urunler" className={linkClass}>Ürünler</NavLink>
        <NavLink to="/admin/bayiler" className={linkClass}>Bayiler</NavLink>
        <NavLink to="/admin/siparisler" className={linkClass}>Siparişler</NavLink>
      </nav>

      {/* Hangi alt sayfa seçildiyse buraya o gelir */}
      <section className="min-w-0">
        <Outlet />
      </section>
    </div>
  );
}