import { createContext, useContext, useEffect, useState, type ReactNode } from "react";
import { apiFetch, refreshSession, setAccessToken } from "./api";

export type User = { id: string; fullName: string; email: string; roles: string[] };

export type LoginResult =
  | { status: "ok" }
  | { status: "twoFactor"; challengeToken: string }
  | { status: "error"; message: string };

type AuthContextValue = {
  user: User | null;
  loading: boolean;
  login: (email: string, password: string) => Promise<LoginResult>;
  verifyTwoFactor: (challengeToken: string, code: string) => Promise<LoginResult>;
  logout: () => Promise<void>;
};

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(true);

  const loadUser = async () => {
    const res = await apiFetch("/api/auth/me");
    setUser(res.ok ? await res.json() : null);
  };

  // Sayfa açılınca: bellekteki token yok ama cookie duruyor olabilir → oturumu geri getirmeyi dene.
  useEffect(() => {
    refreshSession().then(async (ok) => {
      if (ok) await loadUser();
      setLoading(false);
    });
  }, []);

  // Backend'in cevabını LoginResult'a çeviren ortak yardımcı
  const finish = async (res: Response): Promise<LoginResult> => {
    const data = await res.json().catch(() => null);
    if (!res.ok) return { status: "error", message: data?.detail ?? data?.title ?? "Giriş yapılamadı." };
    if (data.requiresTwoFactor) return { status: "twoFactor", challengeToken: data.challengeToken };
    setAccessToken(data.accessToken);
    await loadUser();
    return { status: "ok" };
  };

  const login = async (email: string, password: string) =>
    finish(await apiFetch("/api/auth/login", { method: "POST", body: JSON.stringify({ email, password }) }));

  const verifyTwoFactor = async (challengeToken: string, code: string) =>
    finish(await apiFetch("/api/auth/login/2fa", { method: "POST", body: JSON.stringify({ challengeToken, code }) }));

  const logout = async () => {
    await apiFetch("/api/auth/logout", { method: "POST" }); // Backend refresh token'ı iptal eder, cookie'yi siler
    setAccessToken(null);
    setUser(null);
  };

  return (
    <AuthContext.Provider value={{ user, loading, login, verifyTwoFactor, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth, AuthProvider içinde kullanılmalı.");
  return context;
}