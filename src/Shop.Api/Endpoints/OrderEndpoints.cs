using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Shop.Application.Auth;
using Shop.Application.Catalog;
using Shop.Application.Orders;
using Shop.Domain.Enums;

namespace Shop.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- SEPET ÖZETİ (giriş zorunlu değil; bayi token'ı varsa bayi fiyatıyla hesaplar) ----
        app.MapPost("/api/cart/quote", async (
            CartQuoteRequest req, ClaimsPrincipal user, PriceViewResolver viewResolver, OrderService orders, CancellationToken ct) =>
        {
            var view = await viewResolver.ResolveAsync(user, ct);
            return Results.Ok(await orders.QuoteAsync(req, view, ct));
        });

        // ---- MÜŞTERİ / BAYİ SİPARİŞLERİ (giriş zorunlu) ----
        var mine = app.MapGroup("/api/orders").RequireAuthorization();

        mine.MapPost("", async (
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            PlaceOrderRequest req,
            ClaimsPrincipal user,
            PriceViewResolver viewResolver,
            OrderService orders,
            CancellationToken ct) =>
        {
            var view = await viewResolver.ResolveAsync(user, ct);
            var (order, created) = await orders.PlaceAsync(user.GetUserId(), view, idempotencyKey ?? "", req, ct);

            // Yeni sipariş → 201 Created. Aynı anahtarla tekrar gelindiyse → 200 OK ve AYNI sipariş.
            return created
                ? Results.Created($"/api/orders/{order.OrderNumber}", order)
                : Results.Ok(order);
        });

        mine.MapGet("", async (int? page, int? pageSize, ClaimsPrincipal user, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.ListMineAsync(user.GetUserId(), page, pageSize, ct)));

        mine.MapGet("/{orderNumber}", async (string orderNumber, ClaimsPrincipal user, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.GetMineAsync(user.GetUserId(), orderNumber, ct)));

        mine.MapPost("/{orderNumber}/cancel", async (string orderNumber, ClaimsPrincipal user, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.CancelMineAsync(user.GetUserId(), orderNumber, ct)));

        // ---- ADMIN (2FA'lı) ----
        var admin = app.MapGroup("/api/admin/orders").RequireAuthorization(Policies.AdminOnly);

        admin.MapGet("", async (OrderStatus? status, int? page, int? pageSize, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.ListAllAsync(status, page, pageSize, ct)));

        admin.MapGet("/{orderNumber}", async (string orderNumber, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.GetAsync(orderNumber, ct)));

        admin.MapPost("/{orderNumber}/paid", async (string orderNumber, MarkPaidRequest req, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.MarkPaidAsync(orderNumber, req.PaymentReference, ct)));

        admin.MapPost("/{orderNumber}/preparing", async (string orderNumber, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.MarkPreparingAsync(orderNumber, ct)));

        admin.MapPost("/{orderNumber}/ship", async (string orderNumber, ShipRequest req, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.ShipAsync(orderNumber, req.TrackingNumber, ct)));

        admin.MapPost("/{orderNumber}/delivered", async (string orderNumber, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.MarkDeliveredAsync(orderNumber, ct)));

        admin.MapPost("/{orderNumber}/cancel", async (string orderNumber, OrderService orders, CancellationToken ct) =>
            Results.Ok(await orders.CancelAsync(orderNumber, ct)));

        return app;
    }
}
