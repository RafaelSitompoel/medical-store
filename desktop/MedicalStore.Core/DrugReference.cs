using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace MedicalStore.Core;

public record DrugInfo(string Ndc, string Name, string Generic, string Form, string Ingredients, string Labeler);

/// <summary>Referensi obat bebas dari REST API publik openFDA (data Amerika Serikat, bukan BPOM).
/// Tidak berisi harga atau stok, dan tidak pernah masuk ke katalog jual secara otomatis.</summary>
public class DrugReference(HttpClient http, StoreRepository repository)
{
    private const string Endpoint = "https://api.fda.gov/drug/ndc.json?search=product_type:%22HUMAN+OTC+DRUG%22";

    private record Ingredient(string? Name, string? Strength);
    private record Item(
        [property: JsonPropertyName("product_ndc")] string? Ndc,
        [property: JsonPropertyName("brand_name")] string? Brand,
        [property: JsonPropertyName("generic_name")] string? Generic,
        [property: JsonPropertyName("dosage_form")] string? Form,
        [property: JsonPropertyName("labeler_name")] string? Labeler,
        [property: JsonPropertyName("active_ingredients")] List<Ingredient>? Ingredients);
    private record Totals(int Total);
    private record Meta(Totals Results);
    private record Response(Meta Meta, List<Item> Results);

    /// <summary>Ambil 25 obat dari posisi acak dan simpan. Mengembalikan jumlah yang disimpan.</summary>
    public async Task<int> FetchRandomAsync(CancellationToken ct = default)
    {
        try
        {
            var head = await http.GetFromJsonAsync<Response>(Endpoint + "&limit=1", ct);
            var max = Math.Clamp((head?.Meta.Results.Total ?? 0) - 25, 0, 25000); // batas skip openFDA
            var page = await http.GetFromJsonAsync<Response>($"{Endpoint}&limit=25&skip={Random.Shared.Next(max + 1)}", ct);
            var drugs = (page?.Results ?? [])
                .Where(x => !string.IsNullOrWhiteSpace(x.Ndc) && !string.IsNullOrWhiteSpace(x.Brand ?? x.Generic))
                .Select(x => new DrugInfo(x.Ndc!, (x.Brand ?? x.Generic)!, x.Generic ?? "", x.Form ?? "",
                    string.Join(", ", (x.Ingredients ?? []).Select(i => $"{i.Name} {i.Strength}".Trim())), x.Labeler ?? ""))
                .ToList();
            if (drugs.Count == 0) throw new StoreException("API tidak mengirim data obat.");
            await repository.SaveReferenceAsync(drugs);
            return drugs.Count;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            throw new StoreException("Tidak bisa mengambil data openFDA: " + e.Message);
        }
    }
}
