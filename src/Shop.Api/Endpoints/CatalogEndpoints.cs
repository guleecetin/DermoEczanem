using Shop.Application.Auth;
using Shop.Application.Catalog;

namespace Shop.Api.Endpoints;

/// <summary>
/// Endpoint'ler İNCE: sadece HTTP'yi servise bağlıyor. İş mantığı servislerde (Application katmanı).
/// Böylece aynı mantığı ileride bir Excel toplu yükleme ekranından da kullanabiliriz.
/// </summary>
public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- HERKESE AÇIK: vitrin, giriş gerekmez ----
        app.MapGet("/api/brands", (BrandService s, CancellationToken ct) => s.ListAsync(ct));
        app.MapGet("/api/categories", (CategoryService s, CancellationToken ct) => s.TreeAsync(ct));

        // ---- SADECE ADMIN (2FA'lı) ----
        // Grubun tamamına tek satırda yetki: içine eklenen her endpoint otomatik korunur, unutma riski yok.
        var admin = app.MapGroup("/api/admin").RequireAuthorization(Policies.AdminOnly);

        admin.MapPost("/brands", async (SaveBrandRequest req, BrandService s, CancellationToken ct) =>
        {
            var dto = await s.CreateAsync(req, ct);
            return Results.Created($"/api/brands/{dto.Id}", dto); // 201 Created
        });
        admin.MapPut("/brands/{id:guid}", async (Guid id, SaveBrandRequest req, BrandService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateAsync(id, req, ct)));
        admin.MapDelete("/brands/{id:guid}", async (Guid id, BrandService s, CancellationToken ct) =>
        {
            await s.DeleteAsync(id, ct);
            return Results.NoContent(); // 204: başarılı, döndürecek bir şey yok
        });

        admin.MapPost("/categories", async (SaveCategoryRequest req, CategoryService s, CancellationToken ct) =>
        {
            var node = await s.CreateAsync(req, ct);
            return Results.Created($"/api/categories/{node.Id}", node);
        });
        admin.MapPut("/categories/{id:guid}", async (Guid id, SaveCategoryRequest req, CategoryService s, CancellationToken ct) =>
            Results.Ok(await s.UpdateAsync(id, req, ct)));
        admin.MapDelete("/categories/{id:guid}", async (Guid id, CategoryService s, CancellationToken ct) =>
        {
            await s.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        return app;
    }
}
