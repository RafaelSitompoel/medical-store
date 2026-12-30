using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using MedicalStore.Core;
using MedicalStore.LocalApi;
using Xunit;

namespace MedicalStore.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), "ms-" + Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(_paths.Root)) Directory.Delete(_paths.Root, true); }

    private async Task<StoreRepository> Repo()
    {
        var repo = new StoreRepository(_paths);
        await repo.InitializeAsync();
        return repo;
    }
    private static readonly Customer Buyer = new("Uji Pelanggan", "081200000000", "");

    private class Fake(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) => Task.FromResult(respond(r));
    }

    private sealed class Broken : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) => throw new IOException("putus");
    }

    private static readonly byte[] Payload = RandomNumberGenerator.GetBytes(300_000);
    private static UpdateInfo Info(string? hash = null) =>
        new("9.0.0", "2027-01-01", "https://example.test/setup.exe", Payload.Length, hash ?? Convert.ToHexString(SHA256.HashData(Payload)), "uji");
    private Updater UpdaterWith(Func<HttpContent> content) =>
        new(new HttpClient(new Fake(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = content() })), _paths);

    [Fact]
    public void VersionComparison()
    {
        Assert.True(Updater.IsNewer("1.2.0", "1.1.0"));
        Assert.False(Updater.IsNewer("1.1.0", "1.1.0"));
        Assert.False(Updater.IsNewer("abc", "1.1.0"));
    }

    [Fact]
    public async Task UpdateDownloadIsVerified()
    {
        var file = await UpdaterWith(() => new ByteArrayContent(Payload)).DownloadAsync(Info());
        Assert.Equal(Payload, await File.ReadAllBytesAsync(file));
    }

    [Fact]
    public async Task CorruptOrInterruptedUpdateIsDiscarded()
    {
        await Assert.ThrowsAsync<StoreException>(() => UpdaterWith(() => new ByteArrayContent(Payload)).DownloadAsync(Info(new string('0', 64))));
        await Assert.ThrowsAsync<StoreException>(() => UpdaterWith(() => new ByteArrayContent(Payload[..1000])).DownloadAsync(Info()));
        await Assert.ThrowsAsync<StoreException>(() => UpdaterWith(() => new StreamContent(new Broken())).DownloadAsync(Info()));
        Assert.Empty(Directory.GetFiles(_paths.Cache));
    }

    [Fact]
    public async Task OfflineUpdateCheckFailsCleanly()
    {
        var updater = new Updater(new HttpClient(new Fake(_ => throw new HttpRequestException("offline"))), _paths);
        await Assert.ThrowsAsync<StoreException>(() => updater.CheckAsync());
    }

    [Fact]
    public async Task OldDatabaseIsMigratedWithoutLosingData()
    {
        _paths.EnsureWritable();
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_paths.Database};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE products(id TEXT PRIMARY KEY, name TEXT NOT NULL, category TEXT NOT NULL, price INTEGER NOT NULL,
                  stock INTEGER NOT NULL, description TEXT NOT NULL, prescription INTEGER NOT NULL);
                CREATE TABLE orders(id TEXT PRIMARY KEY, created TEXT NOT NULL, status TEXT NOT NULL, name TEXT NOT NULL,
                  phone TEXT NOT NULL, address TEXT NOT NULL, total INTEGER NOT NULL, items TEXT NOT NULL);
                INSERT INTO products VALUES('lama','Produk Lama','X',1000,3,'',0);
                INSERT INTO orders VALUES('ORD-LAMA','2026-12-29T10:00:00','Menunggu konfirmasi','A','0812','',1000,'1 x Produk Lama');
                """;
            cmd.ExecuteNonQuery();
        }
        var repo = await Repo();
        var old = Assert.Single(await repo.OrdersAsync());
        Assert.Equal(("ORD-LAMA", "Pending"), (old.Id, old.Status));
        Assert.Equal(3, Assert.Single(await repo.ProductsAsync()).Stock);
        Assert.Single(Directory.GetFiles(_paths.Backups, "sebelum-migrasi-*"));
    }

    [Fact]
    public async Task CorruptDatabaseIsRestoredFromBackup()
    {
        var repo = await Repo();
        await repo.SetSettingAsync("name", "tersimpan");
        await repo.AutoBackupAsync();
        await File.WriteAllTextAsync(_paths.Database, new string('x', 5000));
        repo = await Repo();
        Assert.Equal("tersimpan", await repo.GetSettingAsync("name"));
        Assert.Single(Directory.GetFiles(_paths.Root, "*.rusak-*"));
    }

    [Fact]
    public async Task OnlyOneBuyerGetsTheLastItemAndDoubleClickMakesOneOrder()
    {
        var repo = await Repo();
        await repo.UpsertProductsAsync([new Product("akhir", "Stok Terakhir", "X", 1000, 1, "", false)]);
        await repo.SetQtyAsync("akhir", 1);
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { await repo.CheckoutAsync(Buyer); return true; }
            catch (Exception) { return false; }
        }));
        Assert.Equal(1, results.Count(ok => ok));
        var product = (await repo.ProductsAsync()).Single(p => p.Id == "akhir");
        Assert.Equal((0L, 1L, "Out of Stock"), (product.Stock, product.Reserved, product.StockStatus));
    }

    [Fact]
    public async Task StockChangedBeforeCheckoutIsRejected()
    {
        var repo = await Repo();
        await repo.SetQtyAsync("paracetamol", 5);
        var p = (await repo.ProductsAsync()).Single(x => x.Id == "paracetamol");
        await repo.UpsertProductsAsync([p with { Stock = 2 }]);
        await Assert.ThrowsAsync<StoreException>(() => repo.CheckoutAsync(Buyer));
        Assert.Empty(await repo.OrdersAsync());
    }

    [Fact]
    public async Task PreorderNeedsPermissionAndDoesNotTouchStock()
    {
        var repo = await Repo();
        await Assert.ThrowsAsync<StoreException>(() => repo.PreorderAsync("zinc", 1, "081200000000"));
        await repo.SetSettingAsync("preorder", "1");
        await repo.PreorderAsync("zinc", 2, "081200000000");
        Assert.Equal(0, (await repo.ProductsAsync()).Single(p => p.Id == "zinc").Stock);
        Assert.Single(await repo.PreordersAsync());
        await Assert.ThrowsAsync<StoreException>(() => repo.PreorderAsync("paracetamol", 1, "081200000000"));
    }

    [Fact]
    public async Task LocalApiRequiresKeyAndValidatesInput()
    {
        var repo = await Repo();
        var http = new HttpClient(new Fake(_ => throw new HttpRequestException("offline")));
        var host = new LocalApiHost(repo, _paths, new Updater(http, _paths), new CatalogSync(http, repo));
        await host.StartAsync(0);
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(host.Address!) };
            Assert.StartsWith("http://127.0.0.1:", host.Address);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/products", null)).StatusCode);
            client.DefaultRequestHeaders.Add("X-Api-Key", await File.ReadAllTextAsync(_paths.ApiToken));
            Assert.Equal(22, (await (await client.PostAsync("/api/products", null)).Content.ReadFromJsonAsync<List<Product>>())!.Count);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/cart", new { productId = "amoxicillin", qty = 1 })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/cart", new { productId = "paracetamol", qty = 1 })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/orders/checkout", new { name = "Uji API", phone = "081200000000" })).StatusCode);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsync("/api/sync", null)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/updates/check", null)).StatusCode);
        }
        finally { await host.StopAsync(); }
    }
}
