import { useState } from "react";
import { Link } from "react-router";

// Identity hata KODLARI → Türkçe mesaj. Açıklama metni İngilizce ve değişebilir, kod sabittir.
const identityErrors: Record<string, string> = {
  DuplicateEmail: "Bu e-posta adresiyle zaten bir hesap var.",
  DuplicateUserName: "Bu e-posta adresiyle zaten bir hesap var.",
  InvalidEmail: "Geçerli bir e-posta adresi girin.",
  InvalidUserName: "Geçerli bir e-posta adresi girin.",
  PasswordTooShort: "Şifre en az 10 karakter olmalı.",
  PasswordRequiresDigit: "Şifrede en az bir rakam olmalı.",
  PasswordRequiresUpper: "Şifrede en az bir büyük harf olmalı.",
  PasswordRequiresLower: "Şifrede en az bir küçük harf olmalı.",
  fullName: "Ad soyad zorunlu.",
};

// Backend'deki Identity şifre kurallarının aynısı (DependencyInjection.cs). Sadece kullanıcıya rehber.
const passwordRules = [
  { label: "En az 10 karakter", test: (p: string) => p.length >= 10 },
  { label: "Bir rakam", test: (p: string) => /\d/.test(p) },
  { label: "Bir büyük harf", test: (p: string) => /[A-ZÇĞİÖŞÜ]/.test(p) },
  { label: "Bir küçük harf", test: (p: string) => /[a-zçğıöşü]/.test(p) },
];

export function RegisterPage() {
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [done, setDone] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setErrors([]);
    setBusy(true);
    try {
      // Kayıt token istemez, o yüzden apiFetch yerine düz fetch
      const res = await fetch("/api/auth/register", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ fullName, email, password }),
      });

      if (res.ok) {
        setDone(true);
        return;
      }

      const data = await res.json().catch(() => null);
      // ValidationProblem: { errors: { "DuplicateEmail": [...], ... } } → kodları Türkçeye çevir
      const codes = Object.keys(data?.errors ?? {});
      const messages = codes.map((c) => identityErrors[c] ?? data.errors[c][0]);
      // DuplicateEmail + DuplicateUserName aynı mesajı veriyor: tekrarları at
      setErrors(messages.length ? [...new Set(messages)] : ["Kayıt yapılamadı."]);
    } finally {
      setBusy(false);
    }
  };

  if (done) {
    return (
      <div className="mx-auto max-w-sm rounded-lg border border-slate-200 bg-white p-6 text-center">
        <h1 className="mb-2 text-xl font-semibold text-slate-900">Hesabın oluşturuldu</h1>
        <p className="mb-4 text-sm text-slate-600">Şimdi giriş yapabilirsin.</p>
        <Link to="/giris" className="inline-block rounded-md bg-emerald-800 px-4 py-2 text-sm text-white">
          Giriş yap
        </Link>
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-sm">
      <h1 className="mb-6 text-2xl font-semibold text-slate-900">Kayıt ol</h1>

      <form onSubmit={handleSubmit} className="space-y-4 rounded-lg border border-slate-200 bg-white p-6">
        {errors.length > 0 && (
          <ul className="space-y-1 rounded-md bg-red-50 px-3 py-2 text-sm text-red-700">
            {errors.map((m) => <li key={m}>{m}</li>)}
          </ul>
        )}

        <div>
          <label htmlFor="fullName" className="mb-1 block text-sm text-slate-700">Ad soyad</label>
          <input
            id="fullName"
            required
            autoComplete="name"
            value={fullName}
            onChange={(e) => setFullName(e.target.value)}
            className="w-full rounded-md border border-slate-300 px-3 py-2"
          />
        </div>

        <div>
          <label htmlFor="email" className="mb-1 block text-sm text-slate-700">E-posta</label>
          <input
            id="email"
            type="email"
            required
            autoComplete="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            className="w-full rounded-md border border-slate-300 px-3 py-2"
          />
        </div>

        <div>
          <label htmlFor="password" className="mb-1 block text-sm text-slate-700">Şifre</label>
          <input
            id="password"
            type="password"
            required
            autoComplete="new-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            className="w-full rounded-md border border-slate-300 px-3 py-2"
          />
          {/* Her tuşta yeniden çizilir: kural sağlanınca yeşile döner */}
          <ul className="mt-2 space-y-0.5 text-xs">
            {passwordRules.map((r) => (
              <li key={r.label} className={r.test(password) ? "text-emerald-700" : "text-slate-400"}>
                {r.test(password) ? "✓" : "•"} {r.label}
              </li>
            ))}
          </ul>
        </div>

        <button disabled={busy} className="w-full rounded-md bg-emerald-800 py-2 text-white disabled:opacity-50">
          {busy ? "Kaydediliyor..." : "Kayıt ol"}
        </button>

        <p className="text-center text-sm text-slate-600">
          Hesabın var mı? <Link to="/giris" className="text-emerald-800 hover:underline">Giriş yap</Link>
        </p>
      </form>
    </div>
  );
}