using System.Net.Http.Json;

namespace MedicalStore.Core;

/// <summary>
/// Sinkronisasi katalog dari REST API milik toko. Tidak ada alamat bawaan:
/// fitur hanya berjalan bila pengguna mengisi URL layanan yang benar-benar ada.
/// Format respons: array JSON {id,name,category,price,stock,description,requiresPrescription}.
/// </summary>
public class CatalogSync(HttpClient http, StoreRepository repository)
{
    public async Task<int> SyncAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new StoreException("Isi alamat katalog yang diawali https://");
        try
        {
            var products = await http.GetFromJsonAsync<List<ImportRow>>(uri);
            if (products is null || products.Count == 0) throw new StoreException("Server tidak mengirim produk.");
            var result = await repository.ImportAsync(products, "sinkronisasi");
            if (result.Errors.Count > 0 && result.Added + result.Updated == 0) throw new StoreException("Data server ditolak: " + result.Errors[0]);
            return result.Added + result.Updated;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            throw new StoreException("Gagal mengambil katalog: " + e.Message);
        }
    }
}
