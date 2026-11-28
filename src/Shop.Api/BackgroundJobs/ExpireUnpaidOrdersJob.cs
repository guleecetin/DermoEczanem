using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shop.Application.Orders;
using Shop.Domain.Common;

namespace Shop.Api.BackgroundJobs;

public sealed class OrderExpirationOptions
{
    public const string Section = "OrderExpiration";

    /// <summary>Sipariş bu kadar dakika içinde ödenmezse iptal edilir ve stok iade edilir.</summary>
    public int PaymentTimeoutMinutes { get; set; } = 30;

    /// <summary>İş kaç saniyede bir çalışsın.</summary>
    public int IntervalSeconds { get; set; } = 60;

    /// <summary>Bir turda en fazla kaç sipariş işlensin (bir anda binlerce birikirse sunucuyu kilitlemesin).</summary>
    public int BatchSize { get; set; } = 100;
}

/// <summary>
/// NEDEN VAR? Sipariş verilince stok hemen düşüyor (AddItem → DecreaseStock).
/// Müşteri ödeme yapmadan sekmeyi kapatırsa o ürünler sonsuza kadar "ayrılmış" kalır, vitrinde "Tükendi" görünür.
/// Bu iş, ödeme süresi dolan siparişleri iptal edip stoğu geri ekliyor.
///
/// BackgroundService: Uygulama açılınca ExecuteAsync bir kez çağrılır ve uygulama kapanana kadar çalışır.
/// HTTP isteğinden bağımsızdır; kimse bir sayfaya girmese de çalışır.
/// </summary>
public sealed class ExpireUnpaidOrdersJob(
    IServiceScopeFactory scopeFactory,
    IOptions<OrderExpirationOptions> options,
    TimeProvider time,
    ILogger<ExpireUnpaidOrdersJob> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        logger.LogInformation("Ödeme süresi işi başladı: {Timeout} dk zaman aşımı, {Interval} sn aralık", o.PaymentTimeoutMinutes, o.IntervalSeconds);

        // PeriodicTimer: "her X saniyede bir" demenin modern yolu. Task.Delay döngüsünden farkı:
        // bir tur uzun sürerse turlar üst üste binmez, bir sonraki tik beklenir.
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(o.IntervalSeconds), time);
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync(o, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // ÖNEMLİ: Burada yakalamazsak tek bir hata (ör. DB bir anlığına kapandı) bütün işi öldürür,
                    // uygulama çalışmaya devam eder ama siparişler bir daha hiç iptal edilmez. Logla, bir sonraki turda tekrar dene.
                    logger.LogError(ex, "Ödeme süresi işi bir turda hata verdi, sonraki turda tekrar denenecek");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor (Ctrl+C, deploy). Normal, hata değil.
        }
    }

    private async Task RunOnceAsync(OrderExpirationOptions o, CancellationToken ct)
    {
        var cutoff = time.GetUtcNow().UtcDateTime.AddMinutes(-o.PaymentTimeoutMinutes);

        // BackgroundService SINGLETON'dır (uygulama boyunca tek nesne). DbContext ve OrderService ise SCOPED
        // (her HTTP isteğine bir tane). Singleton'a scoped servis enjekte edilemez; o yüzden scope'u biz açıyoruz.
        List<string> orderNumbers;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
            orderNumbers = await orders.FindExpiredUnpaidAsync(cutoff, o.BatchSize, ct);
        }

        foreach (var orderNumber in orderNumbers)
        {
            // Her sipariş KENDİ scope'unda (kendi DbContext'inde): biri patlarsa change tracker'da yarım kalmış
            // değişiklikler bir sonraki siparişin SaveChanges'ına bulaşmaz.
            await using var scope = scopeFactory.CreateAsyncScope();
            var orders = scope.ServiceProvider.GetRequiredService<OrderService>();
            try
            {
                if (await orders.ExpireAsync(orderNumber, cutoff, ct))
                    logger.LogInformation("{OrderNumber} ödeme süresi dolduğu için iptal edildi, stok iade edildi", orderNumber);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Tam bu sırada admin "ödendi" dedi ya da başka bir sunucudaki aynı iş bu siparişi iptal etti. xmin yakaladı.
                logger.LogInformation("{OrderNumber} aynı anda değiştirildi, atlandı", orderNumber);
            }
            catch (DomainException ex)
            {
                // Ör. başka bir sunucu az önce iptal etti → Cancel() "zaten iptal edilmiş" der (beyaz liste kuralı).
                logger.LogInformation("{OrderNumber} atlandı: {Reason}", orderNumber, ex.Message);
            }
        }
    }
}
