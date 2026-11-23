using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Shop.Application.Auth;
using Shop.Application.Dealers;
using Shop.Domain.Enums;

namespace Shop.Api.Endpoints;

public static class DealerEndpoints
{
    public static IEndpointRouteBuilder MapDealerEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- BAYİ ADAYI: giriş yapmış herhangi bir kullanıcı ----
        var me = app.MapGroup("/api/dealers").RequireAuthorization();

        me.MapPost("/apply", async (DealerApplyRequest req, ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.ApplyAsync(user.GetUserId(), req, ct)));

        me.MapGet("/me", async (ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.GetMineAsync(user.GetUserId(), ct)));

        // Dosya yükleme: multipart/form-data, alan adı "file".
        me.MapPost("/me/document", async (IFormFile file, ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                await s.UploadDocumentAsync(user.GetUserId(), stream, file.Length, file.FileName, ct);
                return Results.NoContent();
            })
            // Antiforgery (CSRF token) kontrolü kapalı. Neden güvenli? CSRF, tarayıcının cookie'yi OTOMATİK
            // göndermesinden faydalanır. Bu endpoint kimliği cookie'den değil, Authorization header'ındaki
            // Bearer token'dan alıyor; tarayıcı bu header'ı başka bir sitenin isteğine kendiliğinden eklemez.
            .DisableAntiforgery()
            // İstek gövdesi en fazla 6 MB: 5 MB'lık dosya + form alanları. Daha büyük istek sunucuya hiç alınmaz.
            .WithMetadata(new RequestSizeLimitAttribute(6 * 1024 * 1024));

        // ---- ADMIN (2FA'lı) ----
        var admin = app.MapGroup("/api/admin/dealers").RequireAuthorization(Policies.AdminOnly);

        // ?status=Pending → sadece onay bekleyenler
        admin.MapGet("", async (DealerStatus? status, int? page, int? pageSize, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.ListAsync(status, page, pageSize, ct)));

        // Belgeyi İNDİRİR (Content-Disposition: attachment). Tarayıcıda sayfa olarak açılmaz.
        admin.MapGet("/{id:guid}/document", async (Guid id, DealerService s, CancellationToken ct) =>
        {
            var doc = await s.OpenDocumentAsync(id, ct);
            return Results.File(doc.Content, doc.ContentType, doc.FileName);
        });

        admin.MapPost("/{id:guid}/approve", async (Guid id, ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.ApproveAsync(id, user.GetUserId(), ct)));

        admin.MapPost("/{id:guid}/reject", async (Guid id, RejectDealerRequest req, ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.RejectAsync(id, user.GetUserId(), req.Reason, ct)));

        admin.MapPost("/{id:guid}/suspend", async (Guid id, ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.SuspendAsync(id, user.GetUserId(), ct)));

        admin.MapPost("/{id:guid}/reactivate", async (Guid id, ClaimsPrincipal user, DealerService s, CancellationToken ct) =>
            Results.Ok(await s.ReactivateAsync(id, user.GetUserId(), ct)));

        return app;
    }
}
