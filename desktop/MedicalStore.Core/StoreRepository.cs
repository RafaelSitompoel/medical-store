using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace MedicalStore.Core;

public class StoreRepository(AppPaths paths)
{
    private static readonly string[] Tables = ["products", "cart", "orders", "settings"];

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
            foreach (var p in Seed()) Upsert(c, t, p);
        t.Commit();
    });

    private static IEnumerable<Product> Seed()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("products.json")!;
        return JsonSerializer.Deserialize<List<Product>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static void Upsert(SqliteConnection c, SqliteTransaction t, Product p) => Exec(c, t, """
        INSERT INTO products VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6)
        ON CONFLICT(id) DO UPDATE SET name=$p1, category=$p2, price=$p3, stock=$p4, description=$p5, prescription=$p6
        """, p.Id, p.Name, p.Category, p.Price, p.Stock, p.Description, p.RequiresPrescription ? 1 : 0);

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
        new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetInt64(4), r.GetString(5), r.GetInt64(6) == 1);

    public Task<List<Product>> ProductsAsync() => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, "SELECT * FROM products ORDER BY rowid").ExecuteReader();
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
        using var r = Cmd(c, t, "SELECT p.*, cart.qty FROM cart JOIN products p ON p.id = cart.product_id ORDER BY cart.rowid").ExecuteReader();
        var list = new List<CartLine>();
        while (r.Read()) list.Add(new CartLine(ReadProduct(r), r.GetInt64(7)));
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
            using (var r = Cmd(c, t, "SELECT * FROM products WHERE id=$p0", productId).ExecuteReader())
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
        Exec(c, t, "INSERT INTO orders VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)", order.Id, order.CreatedAt.ToString("O"),
            order.Status, name, phone, order.Customer.Address, order.Total, items);
        foreach (var line in cart) Exec(c, t, "INSERT INTO settings VALUES($p0,$p1)", $"item:{order.Id}:{line.Product.Id}", line.Qty.ToString());
        Exec(c, t, "DELETE FROM cart");
        t.Commit();
        return order;
    });

    public Task<List<Order>> OrdersAsync() => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, "SELECT * FROM orders ORDER BY created DESC").ExecuteReader();
        var list = new List<Order>();
        while (r.Read())
            list.Add(new Order(r.GetString(0), DateTime.Parse(r.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind),
                r.GetString(2), new Customer(r.GetString(3), r.GetString(4), r.GetString(5)), r.GetInt64(6), r.GetString(7)));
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
            using var destination = Open(paths.Database);
            source.BackupDatabase(destination);
        }
        catch (SqliteException) { throw new StoreException("File ini bukan database yang valid."); }
    });
}
