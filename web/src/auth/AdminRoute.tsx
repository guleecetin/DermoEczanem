import type { ReactNode } from "react";
import { Navigate, useLocation } from "react-router";
import { useAuth } from "./AuthContext";

// Admin sayfalarının kapısı. Giriş yoksa girişe, admin değilse uyarıya.
// DİKKAT: Bu sadece kullanıcı deneyimi içindir. Asıl koruma backend'de:
// biri bu kontrolü tarayıcıda atlatsa bile /api/admin/... uçları 403 döner.
export function AdminRoute({ children }: { children: ReactNode }) {
  const { user, loading } = useAuth();
  const location = useLocation();

  if (loading) return <p>Yükleniyor...</p>;
  if (!user) return <Navigate to={`/giris?next=${encodeURIComponent(location.pathname)}`} replace />;
  if (!user.roles.includes("Admin")) return <p className="text-slate-600">Bu sayfaya erişim yetkiniz yok.</p>;

  return children;
}