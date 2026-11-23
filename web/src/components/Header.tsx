import { Link } from "react-router";
import { useAuth } from "../auth/AuthContext";
import { useCart } from "../cart/CartContext";

export function Header() {
  const { count } = useCart();
  const { user, loading, logout } = useAuth();
  const isAdmin = user?.roles.includes("Admin") ?? false;

  return (
    <header className="border-b border-slate-200 bg-white">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-4 py-4">
        <Link to="/" className="text-lg font-semibold text-slate-900">Shop</Link>

        <div className="flex items-center gap-3 text-sm">
          {isAdmin && (
            <Link to="/admin" className="font-medium text-emerald-800">Yönetim</Link>
          )}
          {/* Admin zaten bayi olamaz; diğer herkes görür (giriş yoksa sayfa girişe yönlendirir) */}
          {!isAdmin && (
            <Link to="/bayi-basvuru" className="text-slate-700">Bayi ol</Link>
          )}
          {!loading &&
            (user ? (
              <>
                <Link to="/siparislerim" className="text-slate-700">Siparişlerim</Link>
                <span className="text-slate-600">{user.fullName}</span>
                <button onClick={logout} className="text-slate-500 hover:text-slate-900">Çıkış</button>
              </>
            ) : (
              <>
                <Link to="/giris" className="text-slate-700">Giriş yap</Link>
                <Link to="/kayit" className="text-slate-700">Kayıt ol</Link>
              </>
            ))}
          <Link to="/sepet" className="rounded-md border border-slate-200 px-3 py-1.5 text-slate-700">
            Sepet ({count})
          </Link>
        </div>
      </div>
    </header>
  );
}