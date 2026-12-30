using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace MedicalStore.Core;

public class StoreRepository(AppPaths paths)
{
    private static readonly string[] Tables = ["products", "cart", "orders", "settings"];
    private const int SchemaVersion = 2;
    private const string ProductColumns = """
        p.id, p.name, p.category, p.price, p.stock, p.description, p.prescription,
        (SELECT COALESCE(SUM(CAST(s.value AS INTEGER)),0) FROM settings s JOIN orders o
           ON s.key = 'item:' || o.id || ':' || p.id WHERE o.status <> 'Dibatalkan'),
        p.updated
        """;

    private SqliteConnection Open(string file, SqliteOpenMode mode = SqliteOpenMode.ReadWriteCreate)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Mode = mode, Pooling = false }.ToString());
        c.Open();
        return c;
    }

    private static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? t, string sql, params object[] args)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = t;
        cmd.CommandText = sql;
        for (var i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue($"$p{i}", args[i]);
        return cmd;
    }

    private static int Exec(SqliteConnection c, SqliteTransaction? t, string sql, params object[] args)
    {
        using var cmd = Cmd(c, t, sql, args);
        return cmd.ExecuteNonQuery();
    }

    public Task InitializeAsync() => Task.Run(() =>
    {
        paths.EnsureWritable();
        RecoverIfCorrupt();
        BackupBeforeMigration();
        using var c = Open(paths.Database);
        using var t = c.BeginTransaction();
        Exec(c, t, """
            CREATE TABLE IF NOT EXISTS products(id TEXT PRIMARY KEY, name TEXT NOT NULL, category TEXT NOT NULL,
              price INTEGER NOT NULL, stock INTEGER NOT NULL CHECK(stock >= 0), description TEXT NOT NULL, prescription INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS cart(product_id TEXT PRIMARY KEY, qty INTEGER NOT NULL CHECK(qty > 0));
            CREATE TABLE IF NOT EXISTS orders(id TEXT PRIMARY KEY, created TEXT NOT NULL, status TEXT NOT NULL,
              name TEXT NOT NULL, phone TEXT NOT NULL, address TEXT NOT NULL, total INTEGER NOT NULL, items TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            """);
        // Katalog awal hanya ditulis sekali; update aplikasi tidak menimpa data pengguna.
        if (Convert.ToInt64(Cmd(c, t, "SELECT COUNT(*) FROM products").ExecuteScalar()) == 0)
            {
                Migrate(c, t);
                foreach (var p in Seed()) Upsert(c, t, p);
            }
        Migrate(c, t);
        t.Commit();
    });

    /// <summary>Migrasi hanya menambah kolom/tabel; data lama tidak dihapus.</summary>
    private static void Migrate(SqliteConnection c, SqliteTransaction t)
    {
        if (Convert.ToInt64(Cmd(c, t, "PRAGMA user_version").ExecuteScalar()) >= SchemaVersion) return;
        void Add(string table, string column, string type)
        {
            if (Cmd(c, t, "SELECT 1 FROM pragma_table_info($p0) WHERE name=$p1", table, column).ExecuteScalar() is null)
                Exec(c, t, $"ALTER TABLE {table} ADD COLUMN {column} {type}");
        }
        Add("products", "updated", "TEXT NOT NULL DEFAULT ''");
        Add("orders", "payment", "TEXT NOT NULL DEFAULT 'Bayar di tempat'");
        Exec(c, t, """
            CREATE TABLE IF NOT EXISTS wishlist(product_id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS stock_alerts(product_id TEXT PRIMARY KEY);
            CREATE TABLE IF NOT EXISTS preorders(id TEXT PRIMARY KEY, product_id TEXT NOT NULL, name TEXT NOT NULL,
              qty INTEGER NOT NULL CHECK(qty > 0), contact TEXT NOT NULL, created TEXT NOT NULL);
            """);
        Exec(c, t, $"PRAGMA user_version={SchemaVersion}");
    }

    private bool IsHealthy(string file)
    {
        try
        {
            using var c = Open(file, SqliteOpenMode.ReadWrite);
            return Cmd(c, null, "PRAGMA quick_check").ExecuteScalar() as string == "ok";
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 11 or 26) { return false; } // rusak / bukan database
    }

    /// <summary>File rusak disisihkan (tidak dihapus) lalu diganti backup otomatis terbaru.</summary>
    private void RecoverIfCorrupt()
    {
        if (!File.Exists(paths.Database) || IsHealthy(paths.Database)) return;
        var aside = paths.Database + $".rusak-{DateTime.Now:yyyyMMddHHmmss}";
        File.Move(paths.Database, aside);
        File.Delete(paths.Database + "-journal");
        var backup = Backups().FirstOrDefault(IsHealthy);
        if (backup is not null) File.Copy(backup, paths.Database);
        paths.Log($"Database rusak dipindahkan ke {aside}; dipulihkan dari {backup ?? "(tidak ada backup)"}");
    }

    private void BackupBeforeMigration()
    {
        if (!File.Exists(paths.Database)) return;
        long version;
        using (var c = Open(paths.Database)) version = Convert.ToInt64(Cmd(c, null, "PRAGMA user_version").ExecuteScalar());
        if (version < SchemaVersion) CopyTo(Path.Combine(paths.Backups, $"sebelum-migrasi-{DateTime.Now:yyyyMMddHHmmss}.db"));
    }

    private IEnumerable<string> Backups() => Directory.Exists(paths.Backups)
        ? Directory.GetFiles(paths.Backups, "*.db").OrderByDescending(File.GetLastWriteTimeUtc) : [];

    private void CopyTo(string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var source = Open(paths.Database);
        using var destination = Open(target);
        source.BackupDatabase(destination);
    }

    /// <summary>Satu backup per hari; 7 file otomatis terbaru disimpan.</summary>
    public Task AutoBackupAsync(string reason = "harian") => Task.Run(() =>
    {
        var name = reason == "harian" ? $"auto-{DateTime.Now:yyyyMMdd}.db" : $"{reason}-{DateTime.Now:yyyyMMddHHmmss}.db";
        var target = Path.Combine(paths.Backups, name);
        if (reason == "harian" && File.Exists(target)) return;
        CopyTo(target);
        foreach (var old in Backups().Where(f => Path.GetFileName(f).StartsWith("auto-")).Skip(7)) File.Delete(old);
    });

    private static IEnumerable<Product> Seed()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("products.json")!;
        return JsonSerializer.Deserialize<List<Product>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static void Upsert(SqliteConnection c, SqliteTransaction t, Product p) => Exec(c, t, """
        INSERT INTO products(id,name,category,price,stock,description,prescription,updated) VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)
        ON CONFLICT(id) DO UPDATE SET name=$p1, category=$p2, price=$p3, stock=$p4, description=$p5, prescription=$p6, updated=$p7
        """, p.Id, p.Name, p.Category, p.Price, p.Stock, p.Description, p.RequiresPrescription ? 1 : 0, DateTime.UtcNow.ToString("O"));

    public Task UpsertProductsAsync(IReadOnlyList<Product> products) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var t = c.BeginTransaction();
        foreach (var p in products)
        {
            if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Name) || p.Price <= 0 || p.Stock < 0)
                throw new StoreException("Data katalog dari server tidak valid.");
            Upsert(c, t, p with { Category = p.Category ?? "", Description = p.Description ?? "" });
        }
        t.Commit();
    });

    private static Product ReadProduct(SqliteDataReader r) =>
        new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetInt64(4), r.GetString(5), r.GetInt64(6) == 1, r.GetInt64(7), r.GetString(8));

    public Task<List<Product>> ProductsAsync() => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, $"SELECT {ProductColumns} FROM products p ORDER BY p.rowid").ExecuteReader();
        var list = new List<Product>();
        while (r.Read()) list.Add(ReadProduct(r));
        return list;
    });

    public Task<List<CartLine>> CartAsync() => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        return ReadCart(c, null);
    });

    private static List<CartLine> ReadCart(SqliteConnection c, SqliteTransaction? t)
    {
        using var r = Cmd(c, t, $"SELECT {ProductColumns}, cart.qty FROM cart JOIN products p ON p.id = cart.product_id ORDER BY cart.rowid").ExecuteReader();
        var list = new List<CartLine>();
        while (r.Read()) list.Add(new CartLine(ReadProduct(r), r.GetInt64(9)));
        return list;
    }

    /// <summary>Atur jumlah barang di keranjang; 0 menghapus.</summary>
    public Task SetQtyAsync(string productId, long qty) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var t = c.BeginTransaction();
        if (qty <= 0) Exec(c, t, "DELETE FROM cart WHERE product_id=$p0", productId);
        else
        {
            using (var r = Cmd(c, t, $"SELECT {ProductColumns} FROM products p WHERE p.id=$p0", productId).ExecuteReader())
            {
                if (!r.Read()) throw new StoreException("Produk tidak ditemukan.");
                var p = ReadProduct(r);
                if (p.RequiresPrescription) throw new StoreException("Produk resep memerlukan verifikasi apoteker.");
                if (qty > p.Stock) throw new StoreException(p.Stock == 0 ? $"{p.Name} sedang habis." : $"Stok {p.Name} tersisa {p.Stock}.");
            }
            Exec(c, t, "INSERT INTO cart VALUES($p0,$p1) ON CONFLICT(product_id) DO UPDATE SET qty=$p1", productId, qty);
        }
        t.Commit();
    });

    /// <summary>Pesanan, stok, dan keranjang diubah dalam satu transaksi.</summary>
    public Task<Order> CheckoutAsync(Customer customer) => Task.Run(() =>
    {
        var name = customer.Name.Trim();
        var phone = customer.Phone.Replace(" ", "").Replace("-", "");
        if (name.Length < 3) throw new StoreException("Nama minimal 3 huruf.");
        if (phone.Length < 9 || phone.Length > 15 || !phone.TrimStart('+').All(char.IsAsciiDigit)) throw new StoreException("Nomor HP tidak valid.");

        using var c = Open(paths.Database);
        using var t = c.BeginTransaction();
        var cart = ReadCart(c, t);
        if (cart.Count == 0) throw new StoreException("Keranjang kosong.");
        foreach (var line in cart)
            if (Exec(c, t, "UPDATE products SET stock=stock-$p1 WHERE id=$p0 AND stock>=$p1", line.Product.Id, line.Qty) != 1)
                throw new StoreException($"Stok {line.Product.Name} tidak cukup.");

        var items = string.Join("\n", cart.Select(l => $"{l.Qty} × {l.Product.Name}"));
        var order = new Order("ORD-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), DateTime.Now,
            "Menunggu konfirmasi", new Customer(name, phone, customer.Address.Trim()), cart.Sum(l => l.Subtotal), items);
        Exec(c, t, "INSERT INTO orders(id,created,status,name,phone,address,total,items) VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)", order.Id, order.CreatedAt.ToString("O"),
            order.Status, name, phone, order.Customer.Address, order.Total, items);
        foreach (var line in cart) Exec(c, t, "INSERT INTO settings VALUES($p0,$p1)", $"item:{order.Id}:{line.Product.Id}", line.Qty.ToString());
        Exec(c, t, "DELETE FROM cart");
        t.Commit();
        return order;
    });

    public Task<List<Order>> OrdersAsync() => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, "SELECT id,created,status,name,phone,address,total,items,payment FROM orders ORDER BY created DESC").ExecuteReader();
        var list = new List<Order>();
        while (r.Read())
            list.Add(new Order(r.GetString(0), DateTime.Parse(r.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind),
                r.GetString(2), new Customer(r.GetString(3), r.GetString(4), r.GetString(5)), r.GetInt64(6), r.GetString(7), r.GetString(8)));
        return list;
    });

    public Task CancelOrderAsync(string id) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var t = c.BeginTransaction();
        if (Exec(c, t, "UPDATE orders SET status='Dibatalkan' WHERE id=$p0 AND status<>'Dibatalkan'", id) != 1)
            throw new StoreException("Pesanan sudah dibatalkan.");
        Exec(c, t, """
            UPDATE products SET stock = stock + COALESCE(
              (SELECT CAST(value AS INTEGER) FROM settings WHERE key = 'item:' || $p0 || ':' || products.id), 0)
            """, id);
        t.Commit();
    });

    public Task<string> GetSettingAsync(string key) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        return Cmd(c, null, "SELECT value FROM settings WHERE key=$p0", key).ExecuteScalar() as string ?? "";
    });

    public Task SetSettingAsync(string key, string value) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        Exec(c, null, "INSERT INTO settings VALUES($p0,$p1) ON CONFLICT(key) DO UPDATE SET value=$p1", key, value);
    });

    public Task BackupAsync(string target) => Task.Run(() =>
    {
        if (Path.GetFullPath(target) == Path.GetFullPath(paths.Database)) throw new StoreException("Pilih lokasi lain untuk backup.");
        if (File.Exists(target)) File.Delete(target);
        using var source = Open(paths.Database);
        using var destination = Open(target);
        source.BackupDatabase(destination);
    });

    public Task RestoreAsync(string file) => Task.Run(() =>
    {
        try
        {
            using var source = Open(file, SqliteOpenMode.ReadOnly);
            if (Cmd(source, null, "PRAGMA integrity_check").ExecuteScalar() as string != "ok") throw new StoreException("File backup rusak.");
            foreach (var table in Tables)
                if (Cmd(source, null, "SELECT 1 FROM sqlite_master WHERE type='table' AND name=$p0", table).ExecuteScalar() is null)
                    throw new StoreException("File ini bukan backup Medical Store.");
            using (var destination = Open(paths.Database)) source.BackupDatabase(destination);
            using var c = Open(paths.Database);
            using var t = c.BeginTransaction();
            Migrate(c, t); // backup versi lama
            t.Commit();
        }
        catch (SqliteException) { throw new StoreException("File ini bukan database yang valid."); }
    });

    private Task<HashSet<string>> IdsAsync(string table) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, $"SELECT product_id FROM {table}").ExecuteReader();
        var set = new HashSet<string>();
        while (r.Read()) set.Add(r.GetString(0));
        return set;
    });

    public Task<HashSet<string>> WishlistAsync() => IdsAsync("wishlist");
    public Task<HashSet<string>> StockAlertsAsync() => IdsAsync("stock_alerts");

    public Task ToggleWishAsync(string productId) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        if (Exec(c, null, "DELETE FROM wishlist WHERE product_id=$p0", productId) == 0)
            Exec(c, null, "INSERT INTO wishlist VALUES($p0)", productId);
    });

    public Task SetStockAlertAsync(string productId, bool on) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        Exec(c, null, on ? "INSERT OR IGNORE INTO stock_alerts VALUES($p0)" : "DELETE FROM stock_alerts WHERE product_id=$p0", productId);
    });

    /// <summary>Permintaan pre-order dicatat tanpa mengubah stok.</summary>
    public Task<Preorder> PreorderAsync(string productId, long qty, string contact) => Task.Run(async () =>
    {
        if (await GetSettingAsync("preorder") != "1") throw new StoreException("Pre-order tidak diaktifkan.");
        contact = contact.Trim();
        if (contact.Length < 9) throw new StoreException("Isi nomor HP di tab Keranjang terlebih dahulu.");
        if (qty is < 1 or > 100) throw new StoreException("Jumlah pre-order 1–100.");
        var product = (await ProductsAsync()).FirstOrDefault(p => p.Id == productId) ?? throw new StoreException("Produk tidak ditemukan.");
        if (product.Stock > 0) throw new StoreException("Stok tersedia, gunakan keranjang.");
        if (product.RequiresPrescription) throw new StoreException("Produk resep memerlukan verifikasi apoteker.");
        var order = new Preorder("PRE-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), productId, product.Name, qty, contact, DateTime.Now.ToString("O"));
        using var c = Open(paths.Database);
        Exec(c, null, "INSERT INTO preorders VALUES($p0,$p1,$p2,$p3,$p4,$p5)", order.Id, productId, order.ProductName, qty, contact, order.CreatedAt);
        return order;
    });

    public Task<List<Preorder>> PreordersAsync() => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, "SELECT * FROM preorders ORDER BY created DESC").ExecuteReader();
        var list = new List<Preorder>();
        while (r.Read()) list.Add(new Preorder(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetString(4), r.GetString(5)));
        return list;
    });
}
