using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedicalStore.Core;
using MedicalStore.LocalApi;

namespace MedicalStore.App.ViewModels;

public partial class Input(string label, string value = "", string[]? options = null, bool secret = false) : ObservableObject
{
    public string Label { get; } = label;
    public string[]? Options { get; } = options;
    public bool IsChoice => Options is not null;
    public bool IsText => Options is null;
    public char PasswordChar { get; } = secret ? '●' : '\0';
    [ObservableProperty] private string _value = value;
}
public record Button(string Label, IAsyncRelayCommand Run);
public record Row(string Title, string Detail, IReadOnlyList<Button> Buttons);
public record Bar(string Label, double Value, double Max, string Text)
{
    public bool HasBar => Text.Length > 0; // judul grafik tidak punya batang
}
public record Card(string Label, string Value);
public record Menu(string Name, Permission Permission, string Title);

/// <summary>Satu tata letak untuk semua halaman: kartu, isian, tombol, grafik batang, dan daftar.</summary>
public partial class AdminViewModel(StoreRepository repo, AdminService session, SyncService sync, AppPaths paths,
    Connectivity connectivity, LocalApiHost api) : ObservableObject
{
    private static readonly (string Name, Permission Permission)[] Pages =
    [
        ("Dashboard", Permission.Dashboard), ("Products", Permission.Products), ("Medicine", Permission.Products),
        ("Stock & Restock", Permission.Stock), ("Categories", Permission.Stock), ("Orders", Permission.Orders),
        ("Customers", Permission.Customers), ("Payments", Permission.Payments), ("Prescription", Permission.Prescription),
        ("API Synchronization", Permission.Sync), ("Reports", Permission.Reports), ("Notifications", Permission.Dashboard),
        ("Admin Accounts", Permission.Accounts), ("Settings", Permission.Settings),
    ];

    public ObservableCollection<Menu> Menus { get; } = [];
    public ObservableCollection<Input> Inputs { get; } = [];
    public ObservableCollection<Button> Buttons { get; } = [];
    public ObservableCollection<Card> Cards { get; } = [];
    public ObservableCollection<Bar> Bars { get; } = [];
    public ObservableCollection<Row> Rows { get; } = [];

    [ObservableProperty] private Menu? _selected;
    [ObservableProperty] private string _title = "ADMIN";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _loggedIn;

    /// <summary>Diisi jendela: minta lokasi file untuk dibuka (false) atau disimpan (true).</summary>
    public Func<bool, string, Task<string?>> PickFile { get; set; } = (_, _) => Task.FromResult<string?>(null);

    partial void OnSelectedChanged(Menu? value) { if (value is not null) _ = Show(value.Name); }

    private async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e)
        {
            paths.Log("ADMIN " + e);
            Message = e is StoreException ? e.Message : "Gagal: " + e.Message;
            if (session.Current is null) await ShowLogin();
        }
    }

    private Button Btn(string label, Func<Task> action, string done = "") => new(label, new AsyncRelayCommand(() => Guard(async () =>
    {
        Message = "";
        await action();
        if (done.Length > 0 && Message.Length == 0) Message = done;
    })));

    private void Clear()
    {
        Inputs.Clear(); Buttons.Clear(); Cards.Clear(); Bars.Clear(); Rows.Clear();
    }

    private Input Add(string label, string value = "", string[]? options = null, bool secret = false)
    {
        var input = new Input(label, value, options, secret);
        Inputs.Add(input);
        return input;
    }

    public async Task ShowLogin()
    {
        session.Logout();
        LoggedIn = false;
        Selected = null;
        Menus.Clear();
        Clear();
        var first = !await repo.HasUsersAsync();
        Title = first ? "Buat akun Super Admin pertama" : "Login Admin";
        var name = Add("Nama pengguna");
        var password = Add("Kata sandi (minimal 8 karakter)", secret: true);
        Buttons.Add(Btn(first ? "Buat akun dan masuk" : "Masuk", async () =>
        {
            if (first) await repo.CreateUserAsync(name.Value, password.Value, "Super Admin", "setup");
            await session.LoginAsync(name.Value, password.Value);
            await Enter();
        }));
    }

    private async Task Enter()
    {
        LoggedIn = true;
        Menus.Clear();
        var unread = (await repo.QueryAsync("SELECT COUNT(*) FROM notifications WHERE seen=0"))[0][0];
        foreach (var (name, permission) in Pages)
            if (AdminService.Allows(session.Current!.Role, permission))
                Menus.Add(new Menu(name, permission, name == "Notifications" && unread != "0" ? $"{name} ({unread})" : name));
        Selected = Menus[0];
    }

    [RelayCommand] private Task Logout() => ShowLogin();

    /// <summary>Dipanggil berkala: menyegarkan jumlah notifikasi dan dashboard.</summary>
    public Task PollAsync() => Guard(async () =>
    {
        if (!LoggedIn) return;
        var unread = (await repo.QueryAsync("SELECT COUNT(*) FROM notifications WHERE seen=0"))[0][0];
        var i = Menus.ToList().FindIndex(m => m.Name == "Notifications");
        var title = unread != "0" ? $"Notifications ({unread})" : "Notifications";
        if (i >= 0 && Menus[i].Title != title && Selected?.Name != "Notifications") Menus[i] = Menus[i] with { Title = title };
        if (Selected?.Name == "Dashboard") await Dashboard();
    });

    private Task Show(string page) => Guard(async () =>
    {
        session.Require(Pages.First(p => p.Name == page).Permission);
        Clear();
        Message = "";
        Title = page == "Dashboard" ? "ADMIN DASHBOARD" : page;
        await (page switch
        {
            "Dashboard" => Dashboard(),
            "Products" => Products(medicineOnly: false),
            "Medicine" => Products(medicineOnly: true),
            "Stock & Restock" => Stock(),
            "Categories" => Categories(),
            "Orders" => Orders(payments: false),
            "Customers" => Customers(),
            "Payments" => Orders(payments: true),
            "Prescription" => Prescription(),
            "API Synchronization" => Synchronization(),
            "Reports" => Reports(),
            "Notifications" => Notifications(),
            "Admin Accounts" => Accounts(),
            _ => Settings(),
        });
    });

    private Task Reload() => Show(Selected!.Name);

    private static long N(string s) => long.TryParse(s, out var n) ? n : throw new StoreException($"'{s}' bukan angka bulat.");

    private void Chart(string heading, IEnumerable<(string Label, long Value)> data, bool money)
    {
        var list = data.ToList();
        var max = Math.Max(1, list.Count == 0 ? 1 : list.Max(d => d.Value));
        Bars.Add(new Bar($"— {heading}{(list.Count == 0 ? " (belum ada data)" : "")} —", 0, 1, ""));
        foreach (var (label, value) in list) Bars.Add(new Bar(label, value, max, money ? Format.Rupiah(value) : value.ToString()));
    }

    private async Task<List<(string, long)>> Pairs(string sql) =>
        (await repo.QueryAsync(sql)).Select(r => (r[0], long.Parse(r[1]))).ToList();

    private async Task Dashboard()
    {
        var products = await repo.ProductsAsync();
        var o = (await repo.QueryAsync("""
            SELECT COUNT(*), COALESCE(SUM(status IN ('Pending','Awaiting Payment')),0), COALESCE(SUM(paid<>''),0),
              COALESCE(SUM(status IN ('Cancelled','Rejected')),0), COALESCE(SUM(CASE WHEN paid<>'' THEN total END),0) FROM orders
            """))[0];
        var last = await repo.GetSettingAsync("lastSync");
        var url = await repo.GetSettingAsync("catalogUrl");
        Cards.Clear(); Bars.Clear();
        foreach (var (label, value) in new[]
        {
            ("Total produk", products.Count.ToString()),
            ("Total obat", products.Count(IsMedicine).ToString()),
            ("Total pesanan", o[0]), ("Menunggu", o[1]), ("Transaksi lunas", o[2]), ("Dibatalkan/ditolak", o[3]),
            ("Pendapatan (lunas)", Format.Rupiah(long.Parse(o[4]))),
            ("Stok tersedia", products.Sum(p => p.Stock).ToString()),
            ("Low stock", products.Count(p => p.StockStatus == "Low Stock").ToString()),
            ("Out of stock", products.Count(p => p.StockStatus == "Out of Stock").ToString()),
            ("Server katalog", url.Length == 0 ? "Belum dikonfigurasi" : sync.Status),
            ("Sinkronisasi terakhir", last.Length == 0 ? "Belum pernah" : last),
        }) Cards.Add(new Card(label, value));
        Chart("Penjualan harian", await Pairs("SELECT substr(paid,1,10), SUM(total) FROM orders WHERE paid<>'' GROUP BY 1 ORDER BY 1 DESC LIMIT 14"), true);
        Chart("Penjualan bulanan", await Pairs("SELECT substr(paid,1,7), SUM(total) FROM orders WHERE paid<>'' GROUP BY 1 ORDER BY 1 DESC LIMIT 12"), true);
        Chart("Produk terlaris", products.Where(p => p.Sold > 0).OrderByDescending(p => p.Sold).Take(8).Select(p => (p.Name, p.Sold)), false);
        Chart("Stok obat", products.Where(IsMedicine).OrderBy(p => p.Stock).Take(12).Select(p => (p.Name, p.Stock)), false);
        Chart("Riwayat transaksi per status", await Pairs("SELECT status, COUNT(*) FROM orders GROUP BY status"), false);
    }

    private static bool IsMedicine(Product p) => p.RequiresPrescription || p.Category.StartsWith("Obat") || p.Form.Length > 0;

    private async Task Products(bool medicineOnly)
    {
        var search = Add("Cari nama/kode");
        var fields = new Dictionary<string, Input>
        {
            ["id"] = Add("Kode produk"), ["name"] = Add("Nama"), ["category"] = Add("Kategori"), ["price"] = Add("Harga (Rp)"),
            ["description"] = Add("Deskripsi"), ["brand"] = Add("Merek"), ["registration"] = Add("Nomor registrasi"),
            ["form"] = Add("Bentuk sediaan"), ["min"] = Add("Stok minimum"), ["max"] = Add("Stok maksimum (0 = tanpa batas)"),
            ["expiry"] = Add("Kedaluwarsa (yyyy-MM-dd)"), ["rx"] = Add("Obat resep", "Tidak", ["Tidak", "Ya"]),
        };
        string? Text(string key) => fields[key].Value.Trim().Length == 0 ? null : fields[key].Value.Trim();

        async Task List()
        {
            Rows.Clear();
            foreach (var p in (await repo.ProductsAsync()).Where(p => (!medicineOnly || IsMedicine(p)) &&
                     (p.Name.Contains(search.Value, StringComparison.OrdinalIgnoreCase) || p.Id.Contains(search.Value, StringComparison.OrdinalIgnoreCase))))
            {
                Rows.Add(new Row($"{p.Name}  [{p.Id}]", $"{p.Category} • {Format.Rupiah(p.Price)} • stok {p.Stock} • {p.StockStatus}" +
                    (p.RequiresPrescription ? " • RESEP" : "") + (p.Expiry.Length > 0 ? $" • kedaluwarsa {p.Expiry}" : ""),
                [
                    Btn("Ubah", () =>
                    {
                        foreach (var (key, value) in new[]
                        {
                            ("id", p.Id), ("name", p.Name), ("category", p.Category), ("price", p.Price.ToString()), ("description", p.Description),
                            ("brand", p.Brand), ("registration", p.RegistrationNo), ("form", p.Form), ("min", p.MinStock.ToString()), ("expiry", p.Expiry),
                            ("rx", p.RequiresPrescription ? "Ya" : "Tidak"),
                        }) fields[key].Value = value;
                        return Task.CompletedTask;
                    }),
                    Btn("Hapus", async () => { await repo.DeleteProductAsync(p.Id, session.Require(Permission.Stock)); await List(); }),
                ]));
            }
        }

        Buttons.Add(Btn("Cari", List));
        Buttons.Add(Btn("Simpan produk", async () =>
        {
            var user = session.Require(Permission.Products);
            var result = await repo.ImportAsync([new ImportRow(Text("id"), Text("name"), Text("category"),
                Text("price") is { } price ? N(price) : null, null, Text("description"), fields["rx"].Value == "Ya",
                Text("brand"), Text("registration"), Text("form"), Text("min") is { } min ? N(min) : null, Text("expiry"))], user);
            if (result.Errors.Count > 0) throw new StoreException(result.Errors[0]);
            if (Text("max") is { } max) await repo.SetMaxStockAsync(fields["id"].Value.Trim(), N(max));
            Message = result.Added > 0 ? "Produk ditambahkan. Isi stok lewat Stock & Restock." : "Produk diperbarui.";
            await List();
        }));
        Buttons.Add(Btn("Impor CSV", async () =>
        {
            var user = session.Require(Permission.Stock);
            if (await PickFile(false, "produk.csv") is not { } file) return;
            var result = await repo.ImportAsync(Csv.ReadProducts(await File.ReadAllTextAsync(file)), user);
            Message = $"Impor: {result.Added} baru, {result.Updated} diperbarui, {result.Errors.Count} ditolak. " + string.Join("; ", result.Errors.Take(5));
            await List();
        }));
        Buttons.Add(Btn("Unduh template CSV", async () =>
        {
            if (await PickFile(true, "template-produk.csv") is { } file) await File.WriteAllTextAsync(file, Csv.Header + "\r\n");
        }));
        await List();
    }

    private async Task Stock()
    {
        var products = await repo.ProductsAsync();
        var choices = products.Select(p => $"{p.Id} | {p.Name}").ToArray();
        var product = Add("Produk", choices.FirstOrDefault() ?? "", choices);
        var qty = Add("Jumlah diterima (negatif untuk pengurangan)");
        var note = Add("Keterangan (pemasok / faktur / alasan)");
        Buttons.Add(Btn("Catat stok", async () =>
        {
            var user = session.Require(Permission.Stock);
            await repo.AdjustStockAsync(product.Value.Split(" | ")[0], N(qty.Value), note.Value, user);
            await Reload();
            Message = "Stok diperbarui.";
        }));
        foreach (var p in products.Where(p => p.StockStatus != "In Stock"))
            Rows.Add(new Row($"{p.StockStatus}: {p.Name}", $"tersedia {p.Stock} • minimum {p.MinStock} • dipesan {p.Reserved} • terjual {p.Sold}", []));
        foreach (var m in await repo.QueryAsync("""
            SELECT m.at, COALESCE(p.name, m.product_id), m.qty, m.kind, m.note, m.user FROM stock_moves m
            LEFT JOIN products p ON p.id = m.product_id ORDER BY m.rowid DESC LIMIT 100
            """))
            Rows.Add(new Row($"{m[3]} {m[2]} — {m[1]}", $"{m[0]} • {m[4]} • oleh {m[5]}", []));
    }

    private async Task Categories()
    {
        var name = Add("Kategori baru");
        Buttons.Add(Btn("Tambah", async () => { session.Require(Permission.Stock); await repo.AddCategoryAsync(name.Value); await Reload(); }));
        foreach (var c in await repo.QueryAsync("SELECT c.name, COUNT(p.id) FROM categories c LEFT JOIN products p ON p.category=c.name GROUP BY c.name ORDER BY 1"))
            Rows.Add(new Row(c[0], $"{c[1]} produk",
                [Btn("Hapus", async () => { session.Require(Permission.Stock); await repo.DeleteCategoryAsync(c[0]); await Reload(); })]));
    }

    private async Task Orders(bool payments)
    {
        var where = payments ? "WHERE status='Awaiting Payment' OR paid<>''" : "";
        foreach (var o in await repo.QueryAsync($"SELECT id,status,name,phone,total,items,payment,paid,note,address,created FROM orders {where} ORDER BY created DESC LIMIT 200"))
        {
            var buttons = new List<Button>();
            if (o[1] == "Awaiting Payment" && AdminService.Allows(session.Current!.Role, Permission.Payments))
                foreach (var method in new[] { "Tunai", "Transfer" })
                    buttons.Add(Btn($"Lunas ({method})", async () =>
                    {
                        await repo.MarkPaidAsync(o[0], method, session.Require(Permission.Payments));
                        await Reload();
                    }));
            if (!payments && StoreRepository.Transitions.TryGetValue(o[1], out var next))
                foreach (var status in next.Where(s => s != "Paid"))
                    buttons.Add(Btn(status, async () => { await repo.SetStatusAsync(o[0], status, session.Require(Permission.Orders)); await Reload(); }));
            Rows.Add(new Row($"{o[0]} • {o[1]} • {Format.Rupiah(long.Parse(o[4]))}",
                $"{o[10][..16].Replace('T', ' ')} • {o[2]} ({o[3]}) {o[9]}\n{o[5]}\nPembayaran: {(o[7].Length > 0 ? $"{o[6]}, diterima {o[7]}" : "belum diterima")}" +
                (o[8].Length > 0 ? "\n" + o[8] : ""), buttons));
        }
    }

    private async Task Customers()
    {
        foreach (var c in await repo.QueryAsync("""
            SELECT name, phone, COUNT(*), COALESCE(SUM(CASE WHEN paid<>'' THEN total END),0), MAX(created)
            FROM orders GROUP BY phone, name ORDER BY 5 DESC
            """))
            Rows.Add(new Row($"{c[0]} ({c[1]})", $"{c[2]} pesanan • total lunas {Format.Rupiah(long.Parse(c[3]))} • terakhir {c[4][..10]}", []));
    }

    private async Task Prescription()
    {
        var choices = (await repo.ProductsAsync()).Where(p => p.RequiresPrescription).Select(p => $"{p.Id} | {p.Name} (stok {p.Stock})").ToArray();
        var product = Add("Obat resep", choices.FirstOrDefault() ?? "", choices);
        var qty = Add("Jumlah", "1");
        var patient = Add("Nama pasien");
        var phone = Add("Nomor HP pasien");
        var number = Add("Nomor resep");
        var doctor = Add("Nama dokter");
        Buttons.Add(Btn("Resep asli sudah saya periksa — buat pesanan", async () =>
        {
            var user = session.Require(Permission.Prescription);
            var id = await repo.DispenseAsync(product.Value.Split(" | ")[0], N(qty.Value), new Customer(patient.Value, phone.Value, ""), number.Value, doctor.Value, user);
            await Reload();
            Message = $"Pesanan {id} dibuat, menunggu pembayaran.";
        }));
        foreach (var o in await repo.QueryAsync("SELECT id,name,items,note,status FROM orders WHERE note<>'' ORDER BY created DESC LIMIT 50"))
            Rows.Add(new Row($"{o[0]} • {o[4]}", $"{o[1]} • {o[2]}\n{o[3]}", []));
    }

    private async Task Synchronization()
    {
        var url = Add("Alamat REST API katalog (https://)", await repo.GetSettingAsync("catalogUrl"));
        var saved = await repo.GetSettingAsync("syncMinutes");
        var interval = Add("Interval (menit, 0 = manual)", saved.Length == 0 ? "0" : saved, ["0", "1", "5", "15", "30"]);
        var totals = (await repo.QueryAsync("SELECT COALESCE(SUM(count),0), COALESCE(SUM(ok=0),0) FROM sync_history"))[0];
        foreach (var (label, value) in new[]
        {
            ("REST API", url.Value.Length == 0 ? "Belum dikonfigurasi" : sync.Status),
            ("Local API", api.Address ?? "Tidak aktif"),
            ("Sinkronisasi", sync.Paused ? "Dijeda" : "Aktif"),
            ("Terakhir", await repo.GetSettingAsync("lastSync") is { Length: > 0 } last ? last : "Belum pernah"),
            ("Berikutnya", sync.NextRun?.ToString("HH:mm:ss") ?? "-"),
            ("Produk tersinkron", totals[0]), ("Permintaan gagal", totals[1]),
        }) Cards.Add(new Card(label, value));

        Buttons.Add(Btn("Simpan", async () =>
        {
            var user = session.Require(Permission.Sync);
            if (url.Value.Trim().Length > 0 && !url.Value.Trim().StartsWith("https://")) throw new StoreException("Alamat harus diawali https://");
            await repo.SetSettingAsync("catalogUrl", url.Value.Trim());
            await repo.SetSettingAsync("syncMinutes", interval.Value);
            await repo.LogAsync(user, "pengaturan sinkronisasi", url.Value);
            sync.Trigger();
            Message = "Disimpan.";
        }));
        Button SyncButton(string label) => Btn(label, async () =>
        {
            await repo.LogAsync(session.Require(Permission.Sync), "sinkronisasi manual", "");
            var ok = await sync.SyncNowAsync();
            await Reload();
            Message = ok ? "Sinkronisasi berhasil." : "Sinkronisasi gagal. Lihat riwayat.";
        });
        Buttons.Add(SyncButton("Sync Now"));
        Buttons.Add(SyncButton("Retry Failed Sync"));
        Buttons.Add(Btn(sync.Paused ? "Resume Sync" : "Pause Sync", async () => { sync.Paused = !sync.Paused; await Reload(); }));
        Buttons.Add(Btn("Test API Connection", async () =>
        {
            var target = url.Value.Trim();
            Message = target.Length == 0 ? "Alamat belum diisi."
                : await connectivity.ReachableAsync(target) ? "Alamat merespons." : "Alamat tidak merespons.";
            Message += await connectivity.ReachableAsync(Connectivity.InternetProbe) ? " Internet: online." : " Internet: offline.";
        }));
        foreach (var h in await repo.QueryAsync("SELECT at,ok,count,message FROM sync_history ORDER BY rowid DESC LIMIT 50"))
            Rows.Add(new Row($"{(h[1] == "1" ? "Berhasil" : "Gagal")} — {h[0]}", $"{h[2]} produk • {h[3]}", []));
    }

    private static readonly Dictionary<string, (string[] Head, string Sql)> ReportQueries = new()
    {
        ["Penjualan harian"] = (["Tanggal", "Transaksi", "Total"], "SELECT substr(paid,1,10), COUNT(*), SUM(total) FROM orders WHERE paid<>'' GROUP BY 1 ORDER BY 1 DESC"),
        ["Penjualan bulanan"] = (["Bulan", "Transaksi", "Total"], "SELECT substr(paid,1,7), COUNT(*), SUM(total) FROM orders WHERE paid<>'' GROUP BY 1 ORDER BY 1 DESC"),
        ["Produk terlaris"] = (["Produk", "Terjual"], "SELECT p.name, SUM(CAST(s.value AS INTEGER)) FROM settings s JOIN orders o ON o.paid<>'' JOIN products p ON s.key='item:'||o.id||':'||p.id GROUP BY p.id ORDER BY 2 DESC"),
        ["Stok obat"] = (["Kode", "Nama", "Stok", "Minimum", "Kedaluwarsa"], "SELECT id,name,stock,min_stock,expiry FROM products ORDER BY name"),
        ["Hampir habis"] = (["Kode", "Nama", "Stok", "Minimum"], "SELECT id,name,stock,min_stock FROM products WHERE stock<=min_stock ORDER BY stock"),
        ["Kedaluwarsa"] = (["Kode", "Nama", "Stok", "Tanggal"], "SELECT id,name,stock,expiry FROM products WHERE expiry<>'' AND expiry<date('now','localtime') ORDER BY expiry"),
        ["Riwayat restock"] = (["Waktu", "Produk", "Jumlah", "Keterangan", "Oleh"], "SELECT at,product_id,qty,note,user FROM stock_moves WHERE kind='Restock' ORDER BY rowid DESC"),
        ["Riwayat transaksi"] = (["Nomor", "Tanggal", "Pelanggan", "Status", "Total", "Pembayaran"], "SELECT id,substr(created,1,10),name,status,total,CASE WHEN paid<>'' THEN payment ELSE '' END FROM orders ORDER BY created DESC"),
        ["Riwayat sinkronisasi"] = (["Waktu", "Berhasil", "Produk", "Pesan"], "SELECT at,ok,count,message FROM sync_history ORDER BY rowid DESC"),
        ["Audit log"] = (["Waktu", "Pengguna", "Aksi", "Rincian"], "SELECT at,user,action,detail FROM audit ORDER BY rowid DESC"),
    };

    private Task Reports()
    {
        var kind = Add("Jenis laporan", "Penjualan harian", ReportQueries.Keys.ToArray());
        async Task<List<string[]>> Data()
        {
            session.Require(Permission.Reports);
            var (head, sql) = ReportQueries[kind.Value];
            return [head, .. await repo.QueryAsync(sql)];
        }
        Buttons.Add(Btn("Tampilkan", async () =>
        {
            var data = await Data();
            Rows.Clear();
            foreach (var r in data.Skip(1).Take(200)) Rows.Add(new Row(r[0], string.Join(" • ", r.Skip(1).Select((v, i) => $"{data[0][i + 1]}: {v}")), []));
            Message = $"{data.Count - 1} baris.";
        }));
        Buttons.Add(Btn("Ekspor CSV", async () =>
        {
            var data = await Data();
            if (await PickFile(true, $"{kind.Value}.csv") is { } file) { await File.WriteAllTextAsync(file, Csv.Write(data)); Message = "Tersimpan: " + file; }
        }));
        Buttons.Add(Btn("Ekspor PDF", async () =>
        {
            var data = await Data();
            if (await PickFile(true, $"{kind.Value}.pdf") is { } file) { await File.WriteAllBytesAsync(file, Pdf.Write("Medical Store - " + kind.Value, data)); Message = "Tersimpan: " + file; }
        }));
        return Task.CompletedTask;
    }

    private async Task Notifications()
    {
        Buttons.Add(Btn("Tandai semua dibaca", async () => { await repo.MarkSeenAsync(); await Enter(); }));
        foreach (var n in await repo.QueryAsync("SELECT at,message,seen FROM notifications ORDER BY rowid DESC LIMIT 100"))
            Rows.Add(new Row((n[2] == "0" ? "● " : "") + n[1], n[0], []));
    }

    private async Task Accounts()
    {
        var name = Add("Nama pengguna");
        var password = Add("Kata sandi (minimal 8 karakter)", secret: true);
        var role = Add("Peran", "Inventory Staff", StoreRepository.Roles);
        Buttons.Add(Btn("Buat akun", async () =>
        {
            await repo.CreateUserAsync(name.Value, password.Value, role.Value, session.Require(Permission.Accounts));
            await Reload();
        }));
        foreach (var u in await repo.QueryAsync("SELECT username,role,active FROM users ORDER BY username"))
        {
            var active = u[2] == "1";
            Rows.Add(new Row(u[0], $"{u[1]} • {(active ? "aktif" : "nonaktif")}", [Btn(active ? "Nonaktifkan" : "Aktifkan", async () =>
            {
                await repo.SetUserActiveAsync(u[0], !active, session.Require(Permission.Accounts));
                await Reload();
            }), Btn("Ganti sandi (isi kolom sandi di atas)", () => repo.SetPasswordAsync(u[0], password.Value, session.Require(Permission.Accounts)), "Kata sandi diganti.")]));
        }
    }

    private async Task Settings()
    {
        var address = Add("Alamat toko", await repo.GetSettingAsync("storeAddress"));
        var phone = Add("Telepon toko", await repo.GetSettingAsync("storePhone"));
        var preorder = Add("Pre-order", await repo.GetSettingAsync("preorder") == "1" ? "Aktif" : "Nonaktif", ["Nonaktif", "Aktif"]);
        Cards.Add(new Card("Folder data", paths.Root));
        Buttons.Add(Btn("Simpan", async () =>
        {
            var user = session.Require(Permission.Settings);
            await repo.SetSettingAsync("storeAddress", address.Value);
            await repo.SetSettingAsync("storePhone", phone.Value);
            await repo.SetSettingAsync("preorder", preorder.Value == "Aktif" ? "1" : "0");
            await repo.LogAsync(user, "ubah pengaturan", "");
        }, "Pengaturan disimpan."));
        Buttons.Add(Btn("Backup database", async () =>
        {
            session.Require(Permission.Settings);
            if (await PickFile(true, $"medicalstore-{DateTime.Now:yyyyMMdd}.db") is { } file) { await repo.BackupAsync(file); Message = "Backup tersimpan."; }
        }));
        Buttons.Add(Btn("Restore database (mengganti data)", async () =>
        {
            var user = session.Require(Permission.Settings);
            if (await PickFile(false, "backup.db") is not { } file) return;
            await repo.AutoBackupAsync("sebelum-restore");
            await repo.RestoreAsync(file);
            await repo.LogAsync(user, "restore database", file);
            await ShowLogin();
        }));
    }

    /// <summary>Uji otomatis CI: buka semua halaman admin. Hanya bila belum ada akun sama sekali.</summary>
    public async Task<bool> UiCheckAsync(Action<string> snapshot)
    {
        if (await repo.HasUsersAsync()) return true;
        var password = Guid.NewGuid().ToString("N");
        await ShowLogin();
        await Task.Delay(400);
        snapshot("login");
        await repo.CreateUserAsync("ci-uji", password, "Super Admin", "ci");
        await session.LoginAsync("ci-uji", password);
        await Enter();
        foreach (var menu in Menus.ToList())
        {
            Selected = menu;
            await Task.Delay(400);
            snapshot(menu.Name);
            if (Message.StartsWith("Gagal")) return false;
        }
        var all = Menus.Count == Pages.Length;
        await repo.QueryAsync("DELETE FROM users WHERE username='ci-uji'");
        return all;
    }
}
