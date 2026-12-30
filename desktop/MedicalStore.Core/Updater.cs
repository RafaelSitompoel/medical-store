using System.Diagnostics;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;

namespace MedicalStore.Core;

public record UpdateInfo(string Version, string ReleaseDate, string DownloadUrl, long FileSize, string Sha256, string ReleaseNotes);

public class Updater(HttpClient http, AppPaths paths)
{
    public const string ManifestUrl = "https://github.com/RafaelSitompoel/medical-store/releases/latest/download/update.json";

    public static string CurrentVersion =>
        typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    public static bool IsNewer(string candidate, string? current = null) =>
        System.Version.TryParse(candidate, out var a) && System.Version.TryParse(current ?? CurrentVersion, out var b) && a > b;

    public async Task<UpdateInfo> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            var info = await http.GetFromJsonAsync<UpdateInfo>(ManifestUrl, ct);
            if (info is null || !System.Version.TryParse(info.Version, out _) || info.FileSize <= 0 || info.Sha256?.Length != 64 ||
                !Uri.TryCreate(info.DownloadUrl, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps)
                throw new StoreException("Informasi pembaruan tidak valid.");
            return info;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            throw new StoreException("Tidak bisa memeriksa pembaruan: " + e.Message);
        }
    }

    /// <summary>Unduh ke cache; file hanya dikembalikan bila ukuran dan SHA-256 cocok.</summary>
    public async Task<string> DownloadAsync(UpdateInfo info, IProgress<double>? progress = null)
    {
        var target = Path.Combine(paths.Cache, $"MedicalStore-Setup-{System.Version.Parse(info.Version)}.exe");
        var part = target + ".part";
        try
        {
            Directory.CreateDirectory(paths.Cache);
            using var stall = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            using var response = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, stall.Token);
            response.EnsureSuccessStatusCode();
            string hash;
            long received = 0;
            await using (var input = await response.Content.ReadAsStreamAsync(stall.Token))
            await using (var output = File.Create(part))
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[81920];
                int n;
                while ((n = await input.ReadAsync(buffer, stall.Token)) > 0)
                {
                    stall.CancelAfter(TimeSpan.FromSeconds(30));
                    received += n;
                    if (received > info.FileSize) break;
                    sha.AppendData(buffer, 0, n);
                    await output.WriteAsync(buffer.AsMemory(0, n), stall.Token);
                    progress?.Report((double)received / info.FileSize);
                }
                hash = Convert.ToHexString(sha.GetHashAndReset());
            }
            if (received != info.FileSize) throw new StoreException("Unduhan tidak lengkap. Coba lagi.");
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase)) throw new StoreException("Checksum SHA-256 tidak cocok. File dibuang.");
            File.Move(part, target, true);
            return target;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            throw new StoreException("Unduhan terputus. Coba lagi. " + e.Message);
        }
        finally
        {
            if (File.Exists(part)) File.Delete(part);
        }
    }

    /// <summary>Tanda tangan digital: ditolak bila ada tetapi tidak sah. Installer tanpa tanda tangan hanya dijaga SHA-256.</summary>
    private static void VerifySignature(string file)
    {
        var start = new ProcessStartInfo("powershell.exe") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-Command", "(Get-AuthenticodeSignature -LiteralPath $env:MS_FILE).Status" })
            start.ArgumentList.Add(a);
        start.Environment["MS_FILE"] = file;
        using var p = Process.Start(start)!;
        var status = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit();
        if (status is not ("Valid" or "NotSigned" or "")) throw new StoreException($"Tanda tangan digital installer tidak sah ({status}).");
    }

    public static void Install(string file)
    {
        VerifySignature(file);
        try
        {
            Process.Start(new ProcessStartInfo(file, "/S /RELAUNCH") { UseShellExecute = true, Verb = "runas" });
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new StoreException("Pemasangan dibatalkan. Izin administrator diperlukan.");
        }
    }
}
