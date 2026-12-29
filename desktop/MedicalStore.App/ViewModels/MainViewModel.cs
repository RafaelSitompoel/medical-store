using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedicalStore.Core;

namespace MedicalStore.App.ViewModels;

public class ProductItem(Product product)
{
    public Product Product { get; } = product;
    public string Name => Product.Name;
    public string Category => Product.Category;
    public string Price => Format.Rupiah(Product.Price);
    public string Stock => Product.RequiresPrescription ? "Wajib resep dokter" : Product.Stock == 0 ? "Stok habis" : $"Stok: {Product.Stock}";
    public string Description => Product.Description;
    public bool CanBuy => !Product.RequiresPrescription && Product.Stock > 0;
    public Bitmap? Image { get; } = Load(product.Id);

    private static readonly Dictionary<string, Bitmap?> Cache = [];
    private static Bitmap? Load(string id)
    {
        if (Cache.TryGetValue(id, out var cached)) return cached;
        var uri = new Uri($"avares://MedicalStore/Assets/{id}.webp");
        Bitmap? image = null;
        if (AssetLoader.Exists(uri)) { using var s = AssetLoader.Open(uri); image = new Bitmap(s); }
        return Cache[id] = image;
    }
}

public record CartItem(CartLine Line)
{
    public string Name => Line.Product.Name;
    public long Qty => Line.Qty;
    public string Subtotal => Format.Rupiah(Line.Subtotal);
}

public record OrderItem(Order Order)
{
    public string Title => $"{Order.Id}  •  {Order.CreatedAt:dd-MM-yyyy HH:mm}  •  {Order.Status}";
    public string Detail => $"{Order.Items}\n{Order.Customer.Name} ({Order.Customer.Phone})";
    public string Total => Format.Rupiah(Order.Total);
    public bool CanCancel => Order.Status != "Dibatalkan";
}

public partial class MainViewModel(StoreRepository repository, CatalogSync sync, AppPaths paths) : ObservableObject
{
    private List<Product> _all = [];
    public ObservableCollection<ProductItem> Products { get; } = [];
    public ObservableCollection<CartItem> Cart { get; } = [];
    public ObservableCollection<OrderItem> Orders { get; } = [];
    public ObservableCollection<string> Categories { get; } = [];
    public string[] Sorts { get; } = ["Rekomendasi", "Harga terendah", "Harga tertinggi"];
    public string DataFolder => paths.Root;

    [ObservableProperty] private int _page;
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string? _category = "Semua kategori";
    [ObservableProperty] private int _sort;
    [ObservableProperty] private string _total = "Rp0";
    [ObservableProperty] private string _cartTitle = "Keranjang";
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _phone = "";
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _storeAddress = "";
    [ObservableProperty] private string _storePhone = "";
    [ObservableProperty] private string _catalogUrl = "";

    partial void OnSearchChanged(string value) => Filter();
    partial void OnCategoryChanged(string? value) => Filter();
    partial void OnSortChanged(int value) => Filter();

    private async Task<bool> Guard(Func<Task> action, string success = "")
    {
        try
        {
            await action();
            Message = success;
            return true;
        }
        catch (Exception e)
        {
            paths.Log("ERROR " + e);
            Message = e is StoreException ? e.Message : "Gagal: " + e.Message;
            return false;
        }
    }

    public Task<bool> LoadAsync() => Guard(async () =>
    {
        await repository.InitializeAsync();
        await Refresh();
        Name = await repository.GetSettingAsync("name");
        Phone = await repository.GetSettingAsync("phone");
        Address = await repository.GetSettingAsync("address");
        StoreAddress = await repository.GetSettingAsync("storeAddress");
        StorePhone = await repository.GetSettingAsync("storePhone");
        CatalogUrl = await repository.GetSettingAsync("catalogUrl");
    });

    private async Task Refresh()
    {
        _all = await repository.ProductsAsync();
        var categories = new[] { "Semua kategori" }.Concat(_all.Select(p => p.Category).Distinct()).ToList();
        if (!categories.SequenceEqual(Categories))
        {
            Categories.Clear();
            foreach (var c in categories) Categories.Add(c);
            Category = categories[0];
        }
        Filter();
        var cart = await repository.CartAsync();
        Cart.Clear();
        foreach (var line in cart) Cart.Add(new CartItem(line));
        Total = Format.Rupiah(cart.Sum(l => l.Subtotal));
        CartTitle = $"Keranjang ({cart.Sum(l => l.Qty)})";
        Orders.Clear();
        foreach (var o in await repository.OrdersAsync()) Orders.Add(new OrderItem(o));
    }

    private void Filter()
    {
        var list = _all.Where(p => (Category is null or "Semua kategori" || p.Category == Category) &&
                                   p.Name.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase));
        if (Sort == 1) list = list.OrderBy(p => p.Price);
        if (Sort == 2) list = list.OrderByDescending(p => p.Price);
        Products.Clear();
        foreach (var p in list) Products.Add(new ProductItem(p));
    }

    private long QtyOf(string id) => Cart.FirstOrDefault(c => c.Line.Product.Id == id)?.Qty ?? 0;
    private Task Change(string id, long qty, string success = "") => Guard(async () =>
    {
        await repository.SetQtyAsync(id, qty);
        await Refresh();
    }, success);

    [RelayCommand] private Task Add(ProductItem item) => Change(item.Product.Id, QtyOf(item.Product.Id) + 1, $"{item.Name} masuk keranjang");
    [RelayCommand] private Task Plus(CartItem item) => Change(item.Line.Product.Id, item.Qty + 1);
    [RelayCommand] private Task Minus(CartItem item) => Change(item.Line.Product.Id, item.Qty - 1);
    [RelayCommand] private Task Remove(CartItem item) => Change(item.Line.Product.Id, 0, "Produk dihapus");

    [RelayCommand]
    private async Task Checkout()
    {
        var ok = await Guard(async () =>
        {
            await repository.CheckoutAsync(new Customer(Name, Phone, Address));
            await repository.SetSettingAsync("name", Name);
            await repository.SetSettingAsync("phone", Phone);
            await repository.SetSettingAsync("address", Address);
            await Refresh();
        }, "Pesanan tersimpan di komputer ini. Sampaikan nomor pesanan ke toko.");
        if (ok) Page = 2;
    }

    [RelayCommand]
    private Task Cancel(OrderItem item) => Guard(async () =>
    {
        await repository.CancelOrderAsync(item.Order.Id);
        await Refresh();
    }, "Pesanan dibatalkan, stok dikembalikan");

    [RelayCommand]
    private Task SaveSettings() => Guard(async () =>
    {
        await repository.SetSettingAsync("storeAddress", StoreAddress);
        await repository.SetSettingAsync("storePhone", StorePhone);
        await repository.SetSettingAsync("catalogUrl", CatalogUrl.Trim());
    }, "Pengaturan disimpan");

    [RelayCommand]
    private async Task Sync()
    {
        var count = 0;
        if (await Guard(async () => { count = await sync.SyncAsync(CatalogUrl.Trim()); await Refresh(); }))
            Message = $"{count} produk diperbarui dari server";
    }

    public Task BackupAsync(string file) => Guard(() => repository.BackupAsync(file), "Backup tersimpan: " + file);
    public Task RestoreAsync(string file) => Guard(async () => { await repository.RestoreAsync(file); await Refresh(); }, "Data berhasil dipulihkan");
}
