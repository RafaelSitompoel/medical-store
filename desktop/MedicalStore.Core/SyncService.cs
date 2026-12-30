namespace MedicalStore.Core;

/// <summary>Sinkronisasi katalog terjadwal dengan PeriodicTimer dan exponential backoff.</summary>
public class SyncService(StoreRepository repository, CatalogSync catalog, AppPaths paths)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _failures;
    private bool _requested = true; // sinkron saat aplikasi dimulai

    public bool Paused { get; set; }
    public DateTime? NextRun { get; private set; }
    public string Status { get; private set; } = "belum diuji";

    public void Trigger() => _requested = true;

    public static TimeSpan Delay(int intervalMinutes, int failures) =>
        TimeSpan.FromMinutes(Math.Min(intervalMinutes * Math.Pow(2, Math.Min(failures, 6)), 60));

    public async Task RunAsync(CancellationToken ct = default)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try
            {
                var url = await repository.GetSettingAsync("catalogUrl");
                _ = int.TryParse(await repository.GetSettingAsync("syncMinutes"), out var minutes);
                if (url.Length == 0) { NextRun = null; _requested = false; continue; }
                var due = _requested || (minutes > 0 && NextRun is { } n && DateTime.Now >= n);
                if (!Paused && due) await SyncNowAsync();
                else if (minutes > 0) NextRun ??= DateTime.Now + Delay(minutes, _failures);
                else NextRun = null;
            }
            catch (Exception e) { paths.Log("Sinkronisasi: " + e.Message); }
        } while (await timer.WaitForNextTickAsync(ct));
    }

    public async Task<bool> SyncNowAsync()
    {
        if (!await _gate.WaitAsync(0)) return false; // sedang berjalan
        try
        {
            _requested = false;
            var url = await repository.GetSettingAsync("catalogUrl");
            try
            {
                var count = await catalog.SyncAsync(url);
                _failures = 0;
                Status = "terhubung";
                await repository.SetSettingAsync("lastSync", DateTime.Now.ToString("dd-MM-yyyy HH:mm"));
                await repository.AddSyncHistoryAsync(true, count, "Berhasil");
                return true;
            }
            catch (StoreException e)
            {
                _failures++;
                Status = "gagal";
                await repository.AddSyncHistoryAsync(false, 0, e.Message);
                return false;
            }
            finally
            {
                _ = int.TryParse(await repository.GetSettingAsync("syncMinutes"), out var minutes);
                NextRun = minutes > 0 ? DateTime.Now + Delay(minutes, _failures) : null;
            }
        }
        finally { _gate.Release(); }
    }
}
