using MedicalStore.Core;
using Xunit;

namespace MedicalStore.Tests;

public sealed class AdminTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), "msa-" + Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(_paths.Root)) Directory.Delete(_paths.Root, true); }

    private async Task<StoreRepository> Repo()
    {
        var repo = new StoreRepository(_paths);
        await repo.InitializeAsync();
        return repo;
    }
    private static async Task<Product> Get(StoreRepository r, string id) => (await r.ProductsAsync()).Single(p => p.Id == id);

    [Fact]
    public async Task LoginRolesLockoutAndNoPlainPassword()
    {
        var repo = await Repo();
        await repo.CreateUserAsync("boss", "rahasia-123", "Super Admin", "setup");
        await repo.CreateUserAsync("gudang", "rahasia-456", "Inventory Staff", "boss");
        var session = new AdminService(repo);
        Assert.Throws<StoreException>(() => session.Require(Permission.Dashboard));
        await session.LoginAsync("gudang", "rahasia-456");
        Assert.Equal("gudang", session.Require(Permission.Stock));
        Assert.Throws<StoreException>(() => session.Require(Permission.Payments));
        Assert.False(AdminService.Allows("Administrator", Permission.Prescription));
        for (var i = 0; i < 5; i++) await Assert.ThrowsAsync<StoreException>(() => repo.LoginAsync("boss", "salah-salah"));
        await Assert.ThrowsAsync<StoreException>(() => repo.LoginAsync("boss", "rahasia-123"));
        Assert.DoesNotContain("rahasia", string.Join(' ', (await repo.QueryAsync("SELECT * FROM users")).SelectMany(x => x)));
        await Assert.ThrowsAsync<StoreException>(() => repo.SetUserActiveAsync("boss", false, "gudang"));
    }

    [Fact]
    public async Task PaymentRevenueAndCancellation()
    {
        var repo = await Repo();
        await repo.SetQtyAsync("paracetamol", 3);
        var order = await repo.CheckoutAsync(new Customer("Uji Bayar", "081200000000", ""));
        Assert.Equal((57L, 3L, 0L), ((await Get(repo, "paracetamol")).Stock, (await Get(repo, "paracetamol")).Reserved, (await Get(repo, "paracetamol")).Sold));
        await repo.MarkPaidAsync(order.Id, "Tunai", "boss");
        await Assert.ThrowsAsync<StoreException>(() => repo.MarkPaidAsync(order.Id, "Tunai", "boss"));
        await Assert.ThrowsAsync<StoreException>(() => repo.CancelOrderAsync(order.Id));
        var p = await Get(repo, "paracetamol");
        Assert.Equal((57L, 0L, 3L), (p.Stock, p.Reserved, p.Sold));
    }

    [Fact]
    public async Task RestockIsRecordedAndNeverNegative()
    {
        var repo = await Repo();
        await repo.AdjustStockAsync("zinc", 10, "Faktur 001", "boss");
        await Assert.ThrowsAsync<StoreException>(() => repo.AdjustStockAsync("zinc", -11, "koreksi", "boss"));
        await repo.SetMaxStockAsync("zinc", 12);
        await Assert.ThrowsAsync<StoreException>(() => repo.AdjustStockAsync("zinc", 5, "Faktur 002", "boss"));
        Assert.Equal(10, (await Get(repo, "zinc")).Stock);
        Assert.Single(await repo.QueryAsync("SELECT * FROM stock_moves WHERE kind='Restock'"));
    }

    [Fact]
    public async Task CsvImportValidatesAndKeepsStockWhenEmpty()
    {
        var repo = await Repo();
        var rows = Csv.ReadProducts(Csv.Header + "\nbaru;\"Obat; Uji\";Obat Bebas;5000;;;;;;;;\nparacetamol;;;9000;;;;;;;;\n" +
            "rusak;Tanpa Harga;Vitamin;;;;;;;;;\nbaru;Ganda;Vitamin;1;;;;;;;;\n");
        var result = await repo.ImportAsync(rows, "boss");
        Assert.Equal((1, 1, 2), (result.Added, result.Updated, result.Errors.Count));
        Assert.Equal(("Obat; Uji", 0L), ((await Get(repo, "baru")).Name, (await Get(repo, "baru")).Stock));
        Assert.Equal((9000L, 60L), ((await Get(repo, "paracetamol")).Price, (await Get(repo, "paracetamol")).Stock));
    }

    [Fact]
    public async Task ExpiredAndPrescriptionRules()
    {
        var repo = await Repo();
        await repo.ImportAsync([new ImportRow("paracetamol", null, null, null, null, null, null, Expiry: "2020-01-01")], "boss");
        await Assert.ThrowsAsync<StoreException>(() => repo.SetQtyAsync("paracetamol", 1));
        await Assert.ThrowsAsync<StoreException>(() => repo.DispenseAsync("amoxicillin", 1, new Customer("Pasien", "0812", ""), "", "", "apt"));
        var id = await repo.DispenseAsync("amoxicillin", 2, new Customer("Pasien Uji", "081200000000", ""), "R-001", "Dokter Uji", "apt");
        Assert.Equal(38, (await Get(repo, "amoxicillin")).Stock);
        await repo.SetStatusAsync(id, "Rejected", "apt");
        Assert.Equal(40, (await Get(repo, "amoxicillin")).Stock);
    }

    [Fact]
    public async Task SyncFailureIsLoggedAndBacksOff()
    {
        var repo = await Repo();
        await repo.SetSettingAsync("catalogUrl", "https://tidak-ada.invalid/katalog");
        var sync = new SyncService(repo, new CatalogSync(new HttpClient { Timeout = TimeSpan.FromSeconds(5) }, repo), _paths);
        Assert.False(await sync.SyncNowAsync());
        Assert.Equal("gagal", sync.Status);
        Assert.Single(await repo.QueryAsync("SELECT * FROM sync_history WHERE ok=0"));
        Assert.True(SyncService.Delay(5, 2) > SyncService.Delay(5, 1));
        Assert.Equal(TimeSpan.FromMinutes(60), SyncService.Delay(30, 10));
    }

    [Fact]
    public void ReportsExport()
    {
        string[][] rows = [["Nama", "Total"], ["=HYPERLINK(1)", "5000"]];
        Assert.Contains("\"'=HYPERLINK(1)\"", Csv.Write(rows));
        Assert.StartsWith("%PDF-1.4", System.Text.Encoding.Latin1.GetString(Pdf.Write("Uji", rows)));
    }
}
