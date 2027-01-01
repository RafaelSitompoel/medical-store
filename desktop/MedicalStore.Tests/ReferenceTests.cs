using MedicalStore.Core;
using Xunit;

namespace MedicalStore.Tests;

public sealed class ReferenceTests : IDisposable
{
    private readonly AppPaths _paths = new(Path.Combine(Path.GetTempPath(), "msr-" + Guid.NewGuid().ToString("N")));
    public void Dispose() { if (Directory.Exists(_paths.Root)) Directory.Delete(_paths.Root, true); }

    // memanggil API openFDA asli
    [Fact]
    public async Task FetchesRealDataWithoutTouchingTheCatalog()
    {
        var repo = new StoreRepository(_paths);
        await repo.InitializeAsync();
        var before = (await repo.ProductsAsync()).Count;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var count = await new DrugReference(http, repo).FetchRandomAsync();
        Assert.True(count > 0);
        var saved = await repo.ReferenceAsync();
        Assert.NotEmpty(saved);
        Assert.All(saved, d => Assert.False(string.IsNullOrWhiteSpace(d.Name)));
        Assert.Contains(saved, d => d.Ingredients.Length > 0 && d.Form.Length > 0);
        Assert.Equal(before, (await repo.ProductsAsync()).Count);
    }
}
