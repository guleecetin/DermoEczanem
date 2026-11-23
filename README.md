# Shop — Dermokozmetik E-Ticaret + B2B Bayi Platformu

.NET 10 · PostgreSQL · React + TypeScript (Gün 4'te eklenecek)

## Mimari (Clean Architecture)

```
Shop.Api            → HTTP katmanı (endpoint'ler, hata yönetimi)
Shop.Infrastructure → EF Core, PostgreSQL, dış servisler (ödeme, dosya)
Shop.Application    → Use case'ler (ürün ekle, sipariş ver)
Shop.Domain         → Entity'ler ve iş kuralları. Hiçbir pakete bağımlı değil.
```

Bağımlılık yönü hep içeri doğru: Api → Infrastructure → Application → Domain.

## Kodda uygulanan yasal kurallar

| Kural | Nerede |
|---|---|
| İlaç satışı yasak | `ProductType` enum'unda ilaç değeri yok |
| Kozmetik için ÜTS, takviye için bakanlık kayıt no zorunlu | `Product.UpdateDetails` |
| Fiyat 0 olamaz | `Product.SetPrices` + DB check constraint |
| Bayi, belge onayı olmadan bayi fiyatı göremez | `Dealer.Approve`, `CanSeeDealerPrices` |
| Kart bilgisi saklanmaz | `Order.PaymentProviderRef` sadece işlem no |

## Çalıştırma

```bash
# 1. Veritabanını başlat
docker compose up -d

# 2. EF araçlarını kur (bir kez)
dotnet tool install --global dotnet-ef

# 3. İlk migration'ı oluştur
dotnet ef migrations add InitialCreate -p src/Shop.Infrastructure -s src/Shop.Api -o Persistence/Migrations

# 4. API'yi çalıştır (Development'ta migration otomatik uygulanır)
dotnet run --project src/Shop.Api

# 5. Test et
curl http://localhost:5080/api/health
```
