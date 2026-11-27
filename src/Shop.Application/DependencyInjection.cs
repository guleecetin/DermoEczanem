using Microsoft.Extensions.DependencyInjection;
using Shop.Application.Catalog;
using Shop.Application.Dealers;
using Shop.Application.Orders;

namespace Shop.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Scoped: her HTTP isteği için bir tane. DbContext de scoped, servis onunla aynı ömürde olmalı.
        // Interface yok (IBrandService değil): tek implementasyonu var ve dış dünyaya açılan bir sınır değil.
        // Interface'i sadece gerçekten ihtiyaç olan yerde kullanıyoruz (ITokenService, IAppDbContext gibi).
        services.AddScoped<BrandService>();
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductService>();
        services.AddScoped<ProductImageService>();
        services.AddScoped<PriceViewResolver>();
        services.AddScoped<DealerService>();
        services.AddScoped<OrderService>();
        return services;
    }
}
