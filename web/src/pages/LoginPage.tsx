import { useState, type FormEvent } from "react";
import { Link, Navigate, useNavigate, useSearchParams } from "react-router";
import { useAuth } from "../auth/AuthContext";

export function LoginPage() {
  const { login, verifyTwoFactor, user } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();

  // Girişten sonra nereye dönülecek? (?next=/sepet)
  // GÜVENLİK: Sadece kendi sitemizin içindeki bir adrese izin ver. "//kotu-site.com" gibi bir adrese yönlendirme yok.
  const nextParam = params.get("next") ?? "/";
  const next = nextParam.startsWith("/") && !nextParam.startsWith("//") ? nextParam : "/";

  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [challengeToken, setChallengeToken] = useState<string | null>(null);
  const [code, setCode] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  // Zaten giriş yapmışsa formu gösterme, gideceği yere gönder.
  // Bu satır bütün hook'lardan SONRA olmalı (rules of hooks).
  if (user && !challengeToken) return <Navigate to={next} replace />;

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault(); // Formun sayfayı yenilemesini engelle (SPA!)
    setBusy(true);
    setError(null);

    const result = challengeToken ? await verifyTwoFactor(challengeToken, code) : await login(email, password);

    setBusy(false);
    if (result.status === "ok") navigate(next, { replace: true });
    else if (result.status === "twoFactor") setChallengeToken(result.challengeToken);
    else setError(result.message);
  };

  const input = "mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm";

  return (
    <div className="mx-auto max-w-sm">
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Giriş yap</h1>

      <form onSubmit={onSubmit} className="space-y-4 rounded-lg border border-slate-200 bg-white p-6">
        {!challengeToken ? (
          <>
            <label className="block text-sm text-slate-700">
              E-posta
              <input id="email" type="email" required autoComplete="email" value={email}
                onChange={(e) => setEmail(e.target.value)} className={input} />
            </label>
            <label className="block text-sm text-slate-700">
              Şifre
              <input id="password" type="password" required autoComplete="current-password" value={password}
                onChange={(e) => setPassword(e.target.value)} className={input} />
            </label>
          </>
        ) : (
          <label className="block text-sm text-slate-700">
            Authenticator kodu
            <input id="code" inputMode="numeric" autoComplete="one-time-code" required value={code}
              onChange={(e) => setCode(e.target.value)} className={input} />
          </label>
        )}

        {error && <p className="text-sm text-red-600">{error}</p>}

        <button disabled={busy} className="w-full rounded-md bg-emerald-800 py-2.5 text-sm font-medium text-white disabled:bg-slate-300">
          {busy ? "Bekleyin..." : challengeToken ? "Doğrula" : "Giriş yap"}
        </button>

        {/* 2FA adımında gösterme: o an kullanıcının işi kod girmek */}
        {!challengeToken && (
          <p className="text-center text-sm text-slate-600">
            Hesabın yok mu? <Link to="/kayit" className="text-emerald-800 hover:underline">Kayıt ol</Link>
          </p>
        )}
      </form>
    </div>
  );
}