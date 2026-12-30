using System.Security.Cryptography;
using MedicalStore.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MedicalStore.LocalApi;

public record CartRequest(string? ProductId, long Qty);
public record CheckoutRequest(string? Name, string? Phone, string? Address);
public record IdRequest(string? Id);

/// <summary>API lokal, hanya di 127.0.0.1, dan wajib header X-Api-Key dari file di folder data.</summary>
public class LocalApiHost(StoreRepository repository, AppPaths paths, Updater updater, CatalogSync sync)
{
    private WebApplication? _app;
    public string? Address { get; private set; }

    public async Task StartAsync(int port = 5180)
    {
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k =>
        {
            k.Listen(System.Net.IPAddress.Loopback, port);
            k.Limits.MaxRequestBodySize = 64 * 1024;
            k.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        });
        var app = builder.Build();

        app.Use(async (context, next) =>
        {
            try
            {
                // tolak Host asing (DNS rebinding) dan permintaan tanpa kunci
                if (context.Request.Host.Host is not ("127.0.0.1" or "localhost")) { context.Response.StatusCode = 403; return; }
                if (context.Request.Path != "/api/health" && context.Request.Headers["X-Api-Key"] != key)
                {
                    context.Response.StatusCode = 401;
                    await context.Response.WriteAsJsonAsync(new { error = "Kunci API salah." });
                    return;
                }
                await next();
            }
            catch (Exception e) when (e is StoreException or BadHttpRequestException or System.Text.Json.JsonException)
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new { error = e is StoreException ? e.Message : "Permintaan tidak valid." });
            }
            catch (Exception e)
            {
                paths.Log("API " + e);
                context.Response.StatusCode = 500;
                await context.Response.WriteAsJsonAsync(new { error = "Kesalahan internal." });
            }
            finally { paths.Log($"API {context.Request.Method} {context.Request.Path} {context.Response.StatusCode}"); }
        });

        static string Need(string? value) => string.IsNullOrWhiteSpace(value) ? throw new StoreException("Field wajib kosong.") : value;

        app.MapMethods("/api/health", ["GET", "HEAD"], () => Results.Ok(new { status = "ok" }));
        app.MapPost("/api/products", async () => Results.Ok(await repository.ProductsAsync()));
        app.MapPost("/api/stock", async () => Results.Ok((await repository.ProductsAsync())
            .Select(p => new { p.Id, p.Stock, p.Reserved, status = p.StockStatus, p.UpdatedAt })));
        app.MapPost("/api/cart", async (CartRequest r) =>
        {
            if (r.Qty is < 0 or > 1000) throw new StoreException("Jumlah tidak valid.");
            await repository.SetQtyAsync(Need(r.ProductId), r.Qty);
            return Results.Ok(await repository.CartAsync());
        });
        app.MapPost("/api/orders", async () => Results.Ok(await repository.OrdersAsync()));
        app.MapPost("/api/orders/checkout", async (CheckoutRequest r) =>
            Results.Ok(await repository.CheckoutAsync(new Customer(Need(r.Name), Need(r.Phone), r.Address ?? ""))));
        app.MapPost("/api/sync", async () =>
        {
            var url = await repository.GetSettingAsync("catalogUrl");
            return url.Length == 0
                ? Results.Json(new { error = "Server online belum dikonfigurasi." }, statusCode: 503)
                : Results.Ok(new { updated = await sync.SyncAsync(url) });
        });
        app.MapPost("/api/updates/check", async () =>
        {
            var info = await updater.CheckAsync();
            return Results.Ok(new { current = Updater.CurrentVersion, latest = info, available = Updater.IsNewer(info.Version) });
        });

        await app.StartAsync();
        _app = app;
        Address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        await File.WriteAllTextAsync(paths.ApiToken, key);
    }

    public async Task StopAsync()
    {
        if (_app is null) return;
        await _app.StopAsync();
        await _app.DisposeAsync();
        _app = null;
        Address = null;
    }
}
