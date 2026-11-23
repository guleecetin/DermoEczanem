using System.Security.Claims;
using Shop.Application.Auth;
using Shop.Application.Catalog;

namespace Shop.Api.Endpoints;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- VİTRİN (herkese açık) ----
        // Giriş zorunlu değil, ama token GÖNDERİLDİYSE okunur: onaylı bayi bayi fiyatını görür.
        // [AsParameters]: URL'deki ?q=...&brand=... değerlerini ProductQuery record'una doldurur.
        app.MapGet("/api/products", async (
            [AsParameters] ProductQuery query,
            ClaimsPrincipal user,
            PriceViewResolver viewResolver,
            ProductService products,
            CancellationToken ct) =>
        {
            var view = await viewResolver.ResolveAsync(user, ct);
            return Results.Ok(await products.SearchAsync(query, view, ct));
        });

        app.MapGet("/api/products/{slug}", async (
            string slug,
            ClaimsPrincipal user,
            PriceViewResolver viewResolver,
            ProductService products,
            CancellationToken ct) =>
        {
            var view = await viewResolver.ResolveAsync(user, ct);
            return Results.Ok(await products.GetBySlugAsync(slug, view, ct));
        });

        // ---- ADMIN (2FA'lı) ----
        var admin = app.MapGroup("/api/admin/products").RequireAuthorization(Policies.AdminOnly);

        // Admin listesi: pasif ürünler, bayi fiyatı ve stok adedi dahil her şey.
        admin.MapGet("", async ([AsParameters] ProductQuery query, ProductService products, CancellationToken ct) =>
            Results.Ok(await products.SearchAsync(query, PriceView.Admin, ct)));

        admin.MapGet("/{id:guid}", async (Guid id, ProductService products, CancellationToken ct) =>
            Results.Ok(await products.GetByIdAsync(id, PriceView.Admin, ct)));

        admin.MapPost("", async (SaveProductRequest req, ProductService products, CancellationToken ct) =>
        {
            var created = await products.CreateAsync(req, ct);
            return Results.Created($"/api/products/{created.Slug}", created);
        });

        admin.MapPut("/{id:guid}", async (Guid id, SaveProductRequest req, ProductService products, CancellationToken ct) =>
            Results.Ok(await products.UpdateAsync(id, req, ct)));

        admin.MapDelete("/{id:guid}", async (Guid id, ProductService products, CancellationToken ct) =>
        {
            await products.DeleteAsync(id, ct);
            return Results.NoContent();
        });

        return app;
    }
}
