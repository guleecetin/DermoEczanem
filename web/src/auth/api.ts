// Access token SADECE bellekte. Sayfa yenilenince kaybolur, refreshSession() geri getirir.
let accessToken: string | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
}

// Aynı anda birden fazla yer "token yenile" derse TEK istek gitsin.
// Neden önemli? Backend'de reuse detection var (Gün 2.2): aynı refresh token iki kez kullanılırsa
// backend "çalınmış" sanıp kullanıcının bütün oturumlarını kapatır. İki paralel yenileme = kullanıcı dışarı atılır.
let refreshing: Promise<boolean> | null = null;

export function refreshSession(): Promise<boolean> {
  refreshing ??= fetch("/api/auth/refresh", { method: "POST" }) // Tarayıcı "rt" cookie'sini kendisi ekler
    .then(async (res) => {
      if (!res.ok) {
        accessToken = null;
        return false;
      }
      const data = await res.json();
      accessToken = data.accessToken;
      return true;
    })
    .catch(() => false)
    .finally(() => {
      refreshing = null;
    });
  return refreshing;
}

// Bütün korumalı istekler bunu kullanacak.
export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  const send = () => {
    const headers = new Headers(init.headers);
    if (accessToken) headers.set("Authorization", `Bearer ${accessToken}`);
    if (typeof init.body === "string") headers.set("Content-Type", "application/json");
    return fetch(path, { ...init, headers });
  };

  let res = await send();

  // 401 geldiyse access token'ın süresi dolmuş olabilir: bir kez yenile, isteği bir kez tekrarla.
  if (res.status === 401 && !path.startsWith("/api/auth/") && (await refreshSession())) {
    res = await send();
  }
  return res;
}