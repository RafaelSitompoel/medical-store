namespace MedicalStore.Core;

public class Connectivity(HttpClient http)
{
    public const string InternetProbe = "https://github.com/";

    /// <summary>Dua percobaan dengan batas waktu 6 detik.</summary>
    public async Task<bool> ReachableAsync(string url)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
                using var request = new HttpRequestMessage(HttpMethod.Head, url);
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if (response.IsSuccessStatusCode) return true;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
        }
        return false;
    }
}
