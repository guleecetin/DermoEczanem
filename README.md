# DermoEczanem — Dermokozmetik E-Ticaret ve B2B Bayi Platformu

Dermokozmetik ürünler için hem **son kullanıcıya (B2C)** hem **onaylı bayilere (B2B)** satış yapan, yönetim panelli bir e-ticaret platformu.
Gerçek bir işletme için geliştiriliyor. Bu yüzden güvenlik ve Türkiye'deki kozmetik satış mevzuatı tasarımın merkezinde.

![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-17-4169E1?logo=postgresql&logoColor=white)
![React](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-6-3178C6?logo=typescript&logoColor=white)
![Tailwind](https://img.shields.io/badge/Tailwind_CSS-4-06B6D4?logo=tailwindcss&logoColor=white)

> **Durum:** Aktif geliştirme aşamasında. Çekirdek alışveriş akışı, admin paneli ve bayi süreci çalışıyor. Ödeme entegrasyonu yol haritasında.

---

## İçindekiler
- [Özellikler](#özellikler)
- [Teknolojiler](#teknolojiler)
- [Mimari](#mimari)
- [Öne Çıkan Teknik Kararlar](#öne-çıkan-teknik-kararlar)
- [Güvenlik](#güvenlik)
- [Kodda Uygulanan Yasal Kurallar](#kodda-uygulanan-yasal-kurallar)
- [API Özeti](#api-özeti)
- [Kurulum](#kurulum)
- [Yol Haritası](#yol-haritası)

---

## Özellikler

### Müşteri
- Ürün listeleme: arama, marka/kategori/etiket filtresi, fiyat aralığı, sıralama ve sayfalama
- Ürün detay sayfası ve çoklu ürün görseli
- Sepet, sunucu tarafında hesaplanan sepet özeti (kargo dahil) ve sipariş oluşturma
- Kayıt, giriş ve "Siparişlerim" sayfası, sipariş iptali

### Bayi (B2B)
- Bayi başvurusu ve vergi levhası/belge yükleme
- **Admin onayından sonra** bayi fiyatlarını görme, bayi fiyatıyla sipariş verme
- Bayiye özel kargo kuralı (farklı ücretsiz kargo eşiği)

### Yönetim Paneli
- Ürün, marka ve kategori (ağaç yapısında) yönetimi
- Ürün görseli yükleme/silme
- Sipariş durumu akışı: `Ödeme Bekleniyor → Ödendi → Hazırlanıyor → Kargoda → Teslim Edildi` (iptal/iade dahil)
- Bayi başvurusu onaylama, reddetme, askıya alma; yüklenen belgeyi görüntüleme
- Admin girişinde **iki adımlı doğrulama (2FA) zorunlu**

---

## Teknolojiler

| Katman | Teknoloji |
|---|---|
| Backend | .NET 10, ASP.NET Core Minimal API |
| Veri erişimi | Entity Framework Core 10, Npgsql |
| Veritabanı | PostgreSQL 17 (Docker) |
| Kimlik | ASP.NET Core Identity, JWT Bearer, TOTP 2FA |
| Frontend | React 19, TypeScript, Vite, React Router, Tailwind CSS |

---

## Mimari

Proje **Clean Architecture** ile katmanlara ayrıldı. Bağımlılıklar her zaman içe doğru akar. Domain katmanı hiçbir dış pakete bağımlı değil.

```
┌──────────────────────────────────────────────┐
│  Shop.Api            Minimal API endpoint'leri│
│                      global hata yönetimi     │
├──────────────────────────────────────────────┤
│  Shop.Infrastructure EF Core, PostgreSQL,     │
│                      Identity, JWT, dosya     │
├──────────────────────────────────────────────┤
│  Shop.Application    Use case servisleri,     │
│                      DTO'lar, arayüzler       │
├──────────────────────────────────────────────┤
│  Shop.Domain         Entity'ler, iş kuralları │
│                      (bağımlılık yok)         │
└──────────────────────────────────────────────┘
```

```
.
├── src/
│   ├── Shop.Domain/          # Product, Order, Dealer, Brand, Category + enum'lar
│   ├── Shop.Application/     # ProductService, OrderService, DealerService, ShippingPolicy...
│   ├── Shop.Infrastructure/  # AppDbContext, Configurations, Migrations, Auth, Storage
│   └── Shop.Api/             # Endpoints/, Program.cs
├── web/                      # React + TypeScript istemci (mağaza + admin paneli)
├── docker-compose.yml        # Geliştirme veritabanı
└── Directory.Build.props     # Ortak derleme ayarları (nullable, warnings-as-errors)
```

---

## Öne Çıkan Teknik Kararlar

- **Zengin domain modeli:** Entity'lerin setter'ları `private`. Durum yalnızca `Product.SetPrices`, `Product.DecreaseStock`, `Dealer.Approve` gibi kuralları koruyan metotlarla değişir. Geçersiz bir nesne oluşturulamaz.
- **Optimistic concurrency:** Ürün tablosunda PostgreSQL'in `xmin` sistem kolonu concurrency token olarak kullanılıyor. İki müşteri aynı anda son ürünü almaya çalışırsa ikincisi `409 Conflict` alır ve stok eksiye düşmez.
- **Sipariş snapshot'ı:** Sipariş satırında ürün adı ve birim fiyat, teslimat adresi de siparişte kopya olarak saklanıyor. Ürün sonradan zamlansa ya da adres değişse bile geçmiş siparişler değişmez.
- **Fiyat hesabı sunucuda:** Sepet tutarı ve kargo istemciden alınmaz, `ShippingPolicy` ile sunucuda hesaplanır. Sepet özeti ve sipariş aynı kuralı kullanır.
- **Veritabanı seviyesinde koruma:** Fiyat > 0 ve stok ≥ 0 için `CHECK` constraint'ler, soft delete ile uyumlu filtrelenmiş unique index'ler (slug, barkod) ve etiket araması için `GIN` index var.
- **Merkezi hata yönetimi:** Servisler HTTP bilmez. `NotFoundException`, `ConflictException`, `DomainException` ve PostgreSQL unique ihlali (`23505`) tek bir global handler'da doğru HTTP koduna çevrilir.
- **Derleme disiplini:** Nullable reference types açık, `TreatWarningsAsErrors` ile null hataları derlemede yakalanıyor.

---

## Güvenlik

| Tehdit | Önlem |
|---|---|
| Admin şifresinin çalınması | Admin endpoint'leri `role=Admin` **ve** `amr=mfa` claim'i ister. 2FA kodu olmadan admin alanına girilemez. Kurtarma kodları destekleniyor. |
| Token hırsızlığı (XSS) | Access token kısa ömürlü (15 dk). Refresh token `HttpOnly` cookie'de tutulduğu için JavaScript okuyamaz. |
| Çalınan refresh token'ın tekrar kullanılması | **Refresh token rotation + reuse detection:** Her yenilemede yeni token üretilir. İptal edilmiş bir token tekrar gelirse kullanıcının tüm oturumları kapatılır. |
| Veritabanı sızıntısı | Refresh token'lar veritabanında düz metin değil, **SHA-256 hash** olarak saklanır. Token'lar `RandomNumberGenerator` ile üretilir. |
| Brute force | 5 hatalı denemede hesap 15 dakika kilitlenir. |
| Zararlı dosya yükleme | Dosyanın gerçek türü uzantıya değil **magic bytes** imzasına bakılarak doğrulanır (PDF/PNG/JPEG/WebP). Dosyalar rastgele isimle kaydedilir. |
| Gizli belgelerin açığa çıkması | Statik dosya sunucusu yalnızca `product-images` klasörünü açar. Bayi belgeleri sadece admin yetkisiyle, endpoint üzerinden indirilebilir. |
| Tarayıcının içerik türünü tahmin etmesi | Görsel yanıtlarında `X-Content-Type-Options: nosniff` başlığı var. |
| JWT algoritma manipülasyonu | Doğrulamada yalnızca `HmacSha256` kabul edilir. |
| Ödeme verisi | Kart bilgisi hiçbir zaman saklanmaz. Siparişte sadece ödeme sağlayıcının işlem referansı tutulur. |

---

## Kodda Uygulanan Yasal Kurallar

Kurallar dokümanda kalmıyor, kodun kendisi tarafından zorlanıyor (*make illegal states unrepresentable*):

| Kural | Uygulandığı yer |
|---|---|
| İnternetten ilaç satışı yasak | `ProductType` enum'unda ilaç değeri bilerek yok |
| Kozmetik ürün için ÜTS, takviye edici gıda için Bakanlık kayıt numarası zorunlu | `Product.UpdateDetails` |
| Fiyat sıfır ya da negatif olamaz | `Product.SetPrices` + DB `CHECK` constraint |
| Bayi, belgeleri onaylanmadan bayi fiyatını göremez | `Dealer.Approve`, `CanSeeDealerPrices` |
| Kart bilgisi saklanmaz | `Order.PaymentProviderRef` (yalnızca işlem numarası) |

---

## API Özeti

| Alan | Endpoint'ler | Yetki |
|---|---|---|
| Kimlik | `POST /api/auth/register · login · login/2fa · refresh · logout`, `GET /api/auth/me` | Herkese açık / Giriş yapmış |
| 2FA | `POST /api/auth/2fa/setup · enable` | Giriş yapmış |
| Katalog | `GET /api/products`, `GET /api/products/{slug}`, `GET /api/brands`, `GET /api/categories` | Herkese açık |
| Sepet | `POST /api/cart/quote` | Herkese açık |
| Sipariş | `POST/GET /api/orders`, `GET /api/orders/{no}`, `POST /api/orders/{no}/cancel` | Giriş yapmış |
| Bayi | `POST /api/dealers/apply`, `GET /api/dealers/me`, `POST /api/dealers/me/document` | Giriş yapmış |
| Admin | `/api/admin/products`, `/brands`, `/categories`, `/orders`, `/dealers` | Admin + 2FA |

Örnek ürün sorgusu:
```
GET /api/products?q=serum&brand=la-roche-posay&category=cilt-bakimi&tags=kuru-cilt,spf50&minPrice=100&maxPrice=500&sort=price_asc&page=1&pageSize=20
```

---

## Kurulum

**Gereksinimler:** .NET 10 SDK, Node.js 20+, Docker

```bash
# 1. Veritabanını başlat (yalnızca localhost'a açık)
docker compose up -d

# 2. API'yi çalıştır: Development ortamında migration'lar ve admin seed otomatik uygulanır
dotnet run --project src/Shop.Api
# → http://localhost:5080/api/health

# 3. Frontend'i çalıştır (/api ve /media istekleri Vite proxy ile API'ye gider)
cd web
npm install
npm run dev
```

Geliştirme ortamı ayarları `src/Shop.Api/appsettings.Development.json` dosyasında. Buradaki veritabanı şifresi, JWT anahtarı ve admin bilgileri **yalnızca yerel geliştirme içindir**. Production'da bu değerler ortam değişkenleri veya bir secret store ile verilir. `appsettings.Production.json` ve `.env` dosyaları repoya eklenmez.

---

## Yol Haritası

- [ ] Ödeme sağlayıcı entegrasyonu (iyzico / PayTR) ve 3D Secure
- [ ] Kargo firması entegrasyonu ve takip numarası bildirimi
- [ ] E-posta bildirimleri (sipariş, bayi onayı)
- [ ] Kargo ve kampanya kurallarının admin panelinden yönetilmesi
- [ ] Rate limiting ve audit log
- [ ] Birim ve entegrasyon testleri (xUnit, Testcontainers)
- [ ] CI/CD pipeline ve canlı ortama yayın

---

## Geliştirici

**Gülendam Çetin** · .NET Backend Developer
[gulendamcetin.com.tr](https://gulendamcetin.com.tr) · [LinkedIn](https://linkedin.com/in/gulendamcetin) · [GitHub](https://github.com/guleecetin)
