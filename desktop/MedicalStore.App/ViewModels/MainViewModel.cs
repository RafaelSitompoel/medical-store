using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedicalStore.Core;
using MedicalStore.LocalApi;

namespace MedicalStore.App.ViewModels;

public class ProductItem(Product product, bool wished, bool alerted, bool preorderEnabled)
{
    public Product Product { get; } = product;
    public string Name => Product.Name;
    public string Category => Product.Category;
    public string Price => Format.Rupiah(Product.Price);
    public string Stock => Product.RequiresPrescription ? "Wajib resep dokter"
        : Product.Expired ? "Tidak dijual (kedaluwarsa)" : Product.Stock == 0 ? "OUT OF STOCK" : $"{Product.StockStatus} • {Product.Stock} tersedia • {Product.Reserved} dipesan";
    public bool OutOfStock => !Product.RequiresPrescription && Product.Stock == 0;
    public bool CanPreorder => OutOfStock && preorderEnabled;
    public string WishText => wished ? "♥ Hapus wishlist" : "♡ Wishlist";
    public string AlertText => alerted ? "Batalkan notifikasi" : "Notify Me When Available";
    public bool Alerted => alerted;
    public string Description => Product.Description;
    public bool CanBuy => !Product.RequiresPrescription && !Product.Expired && Product.Stock > 0;
    public bool Prescription => Product.RequiresPrescription;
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
    public string Detail => $"{Order.Items}\n\nPembayaran: {Order.PaymentMethod}\n" +
        $"Penerima: {Order.Customer.Name} ({Order.Customer.Phone})\n" +
        (Order.Customer.Address.Length > 0 ? $"Pengiriman: {Order.Customer.Address}" : "Pengiriman: ambil di toko");
    public string Total => Format.Rupiah(Order.Total);
    public bool CanCancel => Order.Status is "Pending" or "Awaiting Payment";
}

public partial class MainViewModel(StoreRepository repository, AppPaths paths,
    Updater updater, Connectivity connectivity, LocalApiHost localApi, SyncService syncService, DrugReference reference) : ObservableObject
{
    public ObservableCollection<DrugInfo> References { get; } = [];
    [ObservableProperty] private string _referenceSearch = "";
    [ObservableProperty] private string _referenceStatus = "Menunggu koneksi internet…";
    private DateTime _nextReference = DateTime.MinValue;
    private DateTime _nextUpdateCheck = DateTime.MinValue;
    private bool _startup = true;

    partial void OnReferenceSearchChanged(string value) => _ = Guard(ListReference);

    private async Task ListReference()
    {
        var list = await repository.ReferenceAsync(ReferenceSearch);
        References.Clear();
        foreach (var d in list) References.Add(d);
    }

    [RelayCommand]
    public async Task RefreshReferenceAsync()
    {
        _nextReference = DateTime.Now.AddMinutes(15);
        try
        {
            var count = await reference.FetchRandomAsync();
            ReferenceStatus = $"{count} data diambil dari openFDA pada {DateTime.Now:HH:mm}. Berikutnya otomatis 15 menit lagi.";
        }
        catch (StoreException e)
        {
            paths.Log(e.Message);
            ReferenceStatus = "Gagal mengambil data; dicoba lagi otomatis. Data lama tetap ditampilkan.";
        }
        await Guard(ListReference);
    }

    /// <summary>Saat aplikasi dibuka: pasang versi baru tanpa diminta. Dicoba sekali per versi agar tidak berulang.</summary>
    private Task AutoUpdate() => Guard(async () =>
    {
        if (_update is null || !OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("CI") == "true" ||
            Environment.GetCommandLineArgs().Contains("--ui-check")) return;
        if (await repository.GetSettingAsync("autoUpdateTried") == _update.Version) return;
        await repository.SetSettingAsync("autoUpdateTried", _update.Version);
        Page = 4;
        await UpdateNow();
    });

    public Action OpenAdmin { get; set; } = () => { };
    [RelayCommand] private void Admin() => OpenAdmin();

    [RelayCommand]
    private Task AskPharmacist(ProductItem item) => Guard(() => repository.RequestPrescriptionAsync(item.Product.Id),
        "Apoteker diberi tahu. Tunjukkan resep asli kepada apoteker.");

    public Action? Shutdown { get; set; }
    public ObservableCollection<string> Preorders { get; } = [];
    public ObservableCollection<string> UpdateHistory { get; } = [];
    public string CurrentVersion => Updater.CurrentVersion;
    private UpdateInfo? _update;

    [ObservableProperty] private bool _preorderEnabled;
    [ObservableProperty] private string _localStatus = "Local API: memeriksa…";
    [ObservableProperty] private string _internetStatus = "Internet: memeriksa…";
    [ObservableProperty] private string _serverStatus = "Server katalog: belum dikonfigurasi";
    [ObservableProperty] private string _lastSync = "Sinkronisasi terakhir: belum pernah";
    [ObservableProperty] private string _latestVersion = "-";
    [ObservableProperty] private string _updateNotes = "";
    [ObservableProperty] private bool _updateAvailable;
    [ObservableProperty] private double _progress;

    /// <summary>Jalankan Local API, pemantau koneksi, backup, dan riwayat versi.</summary>
    public async Task<bool> StartServicesAsync()
    {
        await Guard(() => repository.AutoBackupAsync());
        var apiOk = await Guard(() => localApi.StartAsync());
        await Guard(async () =>
        {
            var history = await repository.GetSettingAsync("versions");
            if (!history.Split('\n').Any(l => l.StartsWith(CurrentVersion + " ")))
            {
                history = $"{CurrentVersion} — dipasang {DateTime.Now:dd-MM-yyyy HH:mm}\n{history}".Trim();
                await repository.SetSettingAsync("versions", history);
            }
            UpdateHistory.Clear();
            foreach (var line in history.Split('\n')) UpdateHistory.Add(line);
        });
        await Guard(ListReference);
        _ = MonitorAsync();
        _ = syncService.RunAsync();
        return apiOk;
    }

    private bool _wasOnline = true;

    private async Task MonitorAsync()
    {
        while (true)
        {
            var local = localApi.Address is { } a && await connectivity.ReachableAsync(a + "/api/health");
            var internet = await connectivity.ReachableAsync(Connectivity.InternetProbe);
            LocalStatus = local ? $"Local API: aktif ({localApi.Address})" : "Local API: tidak aktif";
            InternetStatus = internet ? "Internet: Online" : "Internet: Offline";
            if (internet && DateTime.Now >= _nextUpdateCheck)
            {
                _nextUpdateCheck = DateTime.Now.AddHours(6);
                await CheckUpdate(silent: true);
                // di tengah pemakaian hanya diberi tahu; dipasang saat aplikasi dibuka lagi
                if (_startup) await AutoUpdate();
                _startup = false;
            }
            if (internet && DateTime.Now >= _nextReference) await RefreshReferenceAsync();
            if (internet && !_wasOnline) syncService.Trigger();
            _wasOnline = internet;
            var url = await repository.GetSettingAsync("catalogUrl");
            ServerStatus = url.Length == 0 ? "Server katalog: belum dikonfigurasi" : "Server katalog: " + syncService.Status;
            var last = await repository.GetSettingAsync("lastSync");
            if (last.Length > 0) LastSync = "Sinkronisasi terakhir: " + last;
            await Task.Delay(TimeSpan.FromSeconds(20));
        }
    }

    private async Task CheckUpdate(bool silent)
    {
        try
        {
            var info = await updater.CheckAsync();
            _update = Updater.IsNewer(info.Version) ? info : null;
            LatestVersion = info.Version;
            UpdateAvailable = _update is not null;
            UpdateNotes = $"{info.ReleaseDate} — {info.FileSize / 1048576.0:0.0} MB\n{info.ReleaseNotes}";
            if (_update is not null) Message = $"Pembaruan {info.Version} tersedia. Buka tab Pembaruan.";
            else if (!silent) Message = "Aplikasi sudah versi terbaru.";
        }
        catch (StoreException e)
        {
            paths.Log("Cek update: " + e.Message);
            if (!silent) Message = e.Message;
        }
    }

    [RelayCommand] private Task CheckForUpdates() => CheckUpdate(silent: false);

    [RelayCommand]
    private Task UpdateNow() => Guard(async () =>
    {
        if (_update is null) return;
        if (!OperatingSystem.IsWindows()) throw new StoreException("Pembaruan otomatis hanya untuk Windows. Unduh paket baru dari halaman Download.");
        Message = "Mengunduh pembaruan…";
        var file = await updater.DownloadAsync(_update, new Progress<double>(p => Progress = p));
        Message = "Checksum cocok. Menyiapkan pemasangan…";
        await repository.AutoBackupAsync("sebelum-update");
        Updater.Install(file); // melempar jika UAC dibatalkan; aplikasi tetap terbuka
        await localApi.StopAsync();
        Shutdown?.Invoke();
    });

    [RelayCommand]
    private Task Wish(ProductItem item) => Guard(async () => { await repository.ToggleWishAsync(item.Product.Id); await Refresh(); });

    [RelayCommand]
    private Task Notify(ProductItem item) => Guard(async () => { await repository.SetStockAlertAsync(item.Product.Id, !item.Alerted); await Refresh(); },
        item.Alerted ? "Notifikasi dibatalkan" : "Anda akan diberi tahu di aplikasi saat stok tersedia lagi");

    [RelayCommand]
    private void Contact() => Message = StorePhone.Length + StoreAddress.Length == 0
        ? "Kontak toko belum diisi (tab Pengaturan)." : $"Hubungi toko: {StorePhone} {StoreAddress}".Trim();

    [RelayCommand]
    private Task PreOrder(ProductItem item) => Guard(async () => { await repository.PreorderAsync(item.Product.Id, 1, Phone); await Refresh(); },
        "Permintaan pre-order dicatat di komputer ini. Produk belum tersedia; hubungi toko untuk konfirmasi.");

    private List<Product> _all = [];
    public ObservableCollection<ProductItem> Products { get; } = [];
    public ObservableCollection<CartItem> Cart { get; } = [];
    public ObservableCollection<OrderItem> Orders { get; } = [];
    public ObservableCollection<string> Categories { get; } = [];
    public string[] Sorts { get; } = ["Rekomendasi", "Harga terendah", "Harga tertinggi"];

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

    partial void OnSearchChanged(string value) => Filter();
    partial void OnCategoryChanged(string? value) => Filter();
    partial void OnSortChanged(int value) => Filter();

    private async Task<bool> Guard(Func<Task> action, string success = "")
    {
        try
        {
            await action();
            if (success.Length > 0) Message = success;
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
        PreorderEnabled = await repository.GetSettingAsync("preorder") == "1";
        var last = await repository.GetSettingAsync("lastSync");
        if (last.Length > 0) LastSync = "Sinkronisasi terakhir: " + last;
        Filter();
    });

    private HashSet<string> _wishes = [], _alerts = [];

    private async Task Refresh()
    {
        _all = await repository.ProductsAsync();
        _wishes = await repository.WishlistAsync();
        _alerts = await repository.StockAlertsAsync();
        var back = _all.Where(p => p.Stock > 0 && _alerts.Contains(p.Id)).ToList();
        foreach (var p in back) { await repository.SetStockAlertAsync(p.Id, false); _alerts.Remove(p.Id); }
        if (back.Count > 0) Message = "Stok tersedia kembali: " + string.Join(", ", back.Select(p => p.Name));
        Preorders.Clear();
        foreach (var o in await repository.PreordersAsync()) Preorders.Add($"{o.Id} — {o.Qty} × {o.ProductName} ({o.Contact}) — belum diproses");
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
        foreach (var p in list) Products.Add(new ProductItem(p, _wishes.Contains(p.Id), _alerts.Contains(p.Id), PreorderEnabled));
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
}
