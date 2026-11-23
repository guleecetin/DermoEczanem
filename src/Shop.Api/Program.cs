using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shop.Api.Endpoints;
using Shop.Application;
using Shop.Application.Auth;
using Shop.Application.Common;
using Shop.Domain.Common;
using Shop.Infrastructure;
using Shop.Infrastructure.Identity;
using Shop.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddProblemDetails();

// Enum'lar JSON'da sayı (2) yerine yazı ("Dermocosmetic") olarak gitsin/gelsin. Frontend için okunur.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Yetkilendirme politikası: "AdminOnly" = token'da role=Admin VE amr=mfa olmalı.
// Yani admin şifresi çalınsa bile, 2FA kodu olmadan admin sayfalarına girilemez.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.AdminOnly, p => p
        .RequireRole(Roles.Admin)
        .RequireClaim("amr", "mfa"));

var app = builder.Build();

// Global hata yakalayıcı: her exception tipini doğru HTTP koduna çeviriyor.
// Servisler HTTP'yi bilmiyor, sadece "bulunamadı" veya "çakışma" diyor; koda çevirmek API'nin işi.
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, title) = ex switch
    {
        NotFoundException e => (StatusCodes.Status404NotFound, e.Message),
        ConflictException e => (StatusCodes.Status409Conflict, e.Message),
        DomainException e => (StatusCodes.Status400BadRequest, e.Message),
        UnauthorizedAccessException => (StatusCodes.Status401Unauthorized, "Oturum bilgisi okunamadı, tekrar giriş yapın."),
        DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Kayıt başka biri tarafından değiştirildi, tekrar deneyin."),
        // Unique index ihlali (PostgreSQL hata kodu 23505): servis kontrolünü aynı anda iki istek geçerse DB yakalar.
        DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } }
            => (StatusCodes.Status409Conflict, "Bu kayıt zaten mevcut."),
        _ => (StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu.")
    };
    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(new { status, title });
}));

if (!app.Environment.IsDevelopment())
    app.UseHsts();

app.UseHttpsRedirection();

// SIRA ÖNEMLİ: Önce "sen kimsin" (Authentication), sonra "buna yetkin var mı" (Authorization).
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
}

app.MapGet("/api/health", async (AppDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "ok", db = "connected" })
        : Results.Problem("Veritabanına bağlanılamadı."));

app.MapAuthEndpoints();
app.MapTwoFactorEndpoints();
app.MapCatalogEndpoints();
app.MapProductEndpoints();
app.MapDealerEndpoints();
app.MapOrderEndpoints();

app.MapGet("/api/admin/ping", () => Results.Ok(new { message = "Admin alanına hoş geldin." }))
   .RequireAuthorization(Policies.AdminOnly);

app.Run();
