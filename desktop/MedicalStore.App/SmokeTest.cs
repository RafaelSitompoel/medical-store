using MedicalStore.Core;

namespace MedicalStore.App;

/// <summary>Uji otomatis pada paket yang sudah terpasang. Hanya berjalan di CI karena membuat pesanan uji.</summary>
public static class SmokeTest
{
    public static async Task<int> Run(AppPaths paths)
    {
        if (Environment.GetEnvironmentVariable("CI") != "true") { Console.Error.WriteLine("--smoke hanya untuk CI"); return 2; }
        try
        {
            var repo = new StoreRepository(paths);
            await repo.InitializeAsync();
            var before = (await repo.OrdersAsync()).Count;

            async Task<long> Stock() => (await repo.ProductsAsync()).First(p => p.Id == "paracetamol").Stock;
            async Task MustFail(Func<Task> action, string name)
            {
                try { await action(); } catch (StoreException) { return; }
                throw new Exception("Seharusnya ditolak: " + name);
            }
            void Check(bool ok, string name) { if (!ok) throw new Exception("GAGAL: " + name); Console.WriteLine("LULUS " + name); }

            var stock = await Stock();
            await repo.SetQtyAsync("paracetamol", 2);
            await MustFail(() => repo.SetQtyAsync("amoxicillin", 1), "obat resep");
            await MustFail(() => repo.SetQtyAsync("zinc", 1), "stok habis");
            await MustFail(() => repo.CheckoutAsync(new Customer("a", "x", "")), "data tidak valid");
            Check(await Stock() == stock, "checkout gagal tidak mengubah stok");
            var order = await repo.CheckoutAsync(new Customer("Uji Otomatis", "081200000000", ""));
            Check(await Stock() == stock - 2 && (await repo.CartAsync()).Count == 0, "checkout");
            Check((await repo.OrdersAsync()).Count == before + 1, "riwayat pesanan");

            var backup = Path.Combine(Path.GetTempPath(), $"ms-backup-{Guid.NewGuid():N}.db");
            await repo.BackupAsync(backup);
            await repo.CancelOrderAsync(order.Id);
            Check(await Stock() == stock, "batal mengembalikan stok");
            await repo.RestoreAsync(backup);
            Check(await Stock() == stock - 2, "restore backup");
            await MustFail(() => repo.RestoreAsync(typeof(SmokeTest).Assembly.Location is { Length: > 0 } dll ? dll : backup + ".tidak-ada"), "restore file salah");
            File.Delete(backup);

            Console.WriteLine($"ORDERS={before + 1} DATA={paths.Root}");
            File.WriteAllText(Path.Combine(paths.Root, "smoke.txt"), (before + 1).ToString());
            paths.Log("Smoke test lulus");
            return 0;
        }
        catch (Exception e)
        {
            paths.Log("Smoke test gagal: " + e);
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
