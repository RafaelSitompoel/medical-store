using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace MedicalStore.Core;

public record ImportRow(string? Id, string? Name, string? Category, long? Price, long? Stock, string? Description,
    bool? RequiresPrescription, string? Brand = null, string? RegistrationNo = null, string? Form = null,
    long? MinStock = null, string? Expiry = null);
public record ImportResult(int Added, int Updated, List<string> Errors);
public record User(string Username, string Role, bool Active);

public partial class StoreRepository
{
    public static readonly Dictionary<string, string[]> Transitions = new()
    {
        ["Pending"] = ["Confirmed", "Awaiting Payment", "Rejected", "Cancelled"],
        ["Confirmed"] = ["Awaiting Payment", "Rejected", "Cancelled"],
        ["Awaiting Payment"] = ["Paid", "Rejected", "Cancelled"],
        ["Paid"] = ["Processing", "Completed"],
        ["Processing"] = ["Ready to Ship", "Completed"],
        ["Ready to Ship"] = ["Shipped", "Completed"],
        ["Shipped"] = ["Completed"],
    };

    private static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

    private static void Move(SqliteConnection c, SqliteTransaction t, string productId, long qty, string kind, string note, string user) =>
        Exec(c, t, "INSERT INTO stock_moves VALUES($p0,$p1,$p2,$p3,$p4,$p5)", Now(), productId, qty, kind, note, user);
    private static void Note(SqliteConnection c, SqliteTransaction? t, string message) =>
        Exec(c, t, "INSERT INTO notifications(at,message) VALUES($p0,$p1)", Now(), message);
    private static void Audit(SqliteConnection c, SqliteTransaction? t, string user, string action, string detail) =>
        Exec(c, t, "INSERT INTO audit VALUES($p0,$p1,$p2,$p3)", Now(), user, action, detail);

    private static void NoteStock(SqliteConnection c, SqliteTransaction t, string productId)
    {
        using var r = Cmd(c, t, "SELECT name, stock, min_stock FROM products WHERE id=$p0", productId).ExecuteReader();
        if (r.Read() && r.GetInt64(1) <= r.GetInt64(2))
            Note(c, t, r.GetInt64(1) == 0 ? $"Stok habis: {r.GetString(0)}" : $"Stok hampir habis: {r.GetString(0)} ({r.GetInt64(1)})");
    }

    private Task Write(Action<SqliteConnection, SqliteTransaction> work) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var t = c.BeginTransaction();
        work(c, t);
        t.Commit();
    });

    /// <summary>Baca hasil query menjadi baris teks (untuk tabel dan laporan).</summary>
    public Task<List<string[]>> QueryAsync(string sql, params object[] args) => Task.Run(() =>
    {
        using var c = Open(paths.Database);
        using var r = Cmd(c, null, sql, args).ExecuteReader();
        var rows = new List<string[]>();
        while (r.Read())
            rows.Add(Enumerable.Range(0, r.FieldCount)
                .Select(i => Convert.ToString(r.GetValue(i), System.Globalization.CultureInfo.InvariantCulture) ?? "").ToArray());
        return rows;
    });

    public Task SaveReferenceAsync(IEnumerable<DrugInfo> drugs) => Write((c, t) =>
    {
        foreach (var d in drugs)
            Exec(c, t, "INSERT OR REPLACE INTO drug_reference VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
                d.Ndc, d.Name, d.Generic, d.Form, d.Ingredients, d.Labeler, Now());
        // simpan 500 data terbaru saja
        Exec(c, t, "DELETE FROM drug_reference WHERE rowid NOT IN (SELECT rowid FROM drug_reference ORDER BY rowid DESC LIMIT 500)");
    });

    public async Task<List<DrugInfo>> ReferenceAsync(string search = "") =>
        (await QueryAsync("SELECT ndc,name,generic,form,ingredients,labeler FROM drug_reference " +
            "WHERE instr(lower(name || ' ' || generic || ' ' || ingredients), lower($p0)) > 0 OR $p0 = '' ORDER BY rowid DESC LIMIT 100", search.Trim()))
        .Select(r => new DrugInfo(r[0], r[1], r[2], r[3], r[4], r[5])).ToList();

    public Task LogAsync(string user, string action, string detail) => Write((c, t) => Audit(c, t, user, action, detail));
    public Task NotifyAsync(string message) => Write((c, t) => Note(c, t, message));
    public Task MarkSeenAsync() => Write((c, t) => Exec(c, t, "UPDATE notifications SET seen=1"));
    public Task AddSyncHistoryAsync(bool ok, int count, string message) => Write((c, t) =>
    {
        Exec(c, t, "INSERT INTO sync_history VALUES($p0,$p1,$p2,$p3)", Now(), ok ? 1 : 0, count, message);
        if (!ok) Note(c, t, "Sinkronisasi gagal: " + message);
    });

    public async Task RequestPrescriptionAsync(string productId)
    {
        var p = (await ProductsAsync()).FirstOrDefault(x => x.Id == productId) ?? throw new StoreException("Produk tidak ditemukan.");
        await NotifyAsync($"Perlu verifikasi apoteker: {p.Name}");
    }

    public Task SetStatusAsync(string id, string status, string user) => Write((c, t) =>
    {
        var current = Cmd(c, t, "SELECT status FROM orders WHERE id=$p0", id).ExecuteScalar() as string
            ?? throw new StoreException("Pesanan tidak ditemukan.");
        if (!Transitions.TryGetValue(current, out var next) || !next.Contains(status))
            throw new StoreException($"Status {current} tidak bisa diubah menjadi {status}.");
        Exec(c, t, "UPDATE orders SET status=$p1 WHERE id=$p0", id, status);
        if (status is "Cancelled" or "Rejected")
        {
            var items = new List<(string Product, long Qty)>();
            using (var r = Cmd(c, t, "SELECT substr(key, length($p0)+1), value FROM settings WHERE key LIKE $p0 || '%'", $"item:{id}:").ExecuteReader())
                while (r.Read()) items.Add((r.GetString(0), long.Parse(r.GetString(1))));
            foreach (var (product, qty) in items)
            {
                Exec(c, t, "UPDATE products SET stock=stock+$p1 WHERE id=$p0", product, qty);
                Move(c, t, product, qty, status, id, user);
            }
            Note(c, t, $"Pesanan {id}: {status}");
        }
        Audit(c, t, user, "status pesanan", $"{id} -> {status}");
    });

    /// <summary>Lunas hanya setelah admin memastikan uang diterima.</summary>
    public Task MarkPaidAsync(string id, string method, string user) => Write((c, t) =>
    {
        if (method is not ("Tunai" or "Transfer")) throw new StoreException("Metode pembayaran tidak dikenal.");
        if (Exec(c, t, "UPDATE orders SET status='Paid', paid=$p1, payment=$p2 WHERE id=$p0 AND status='Awaiting Payment' AND paid=''", id, Now(), method) != 1)
            throw new StoreException("Pesanan ini tidak sedang menunggu pembayaran.");
        Note(c, t, $"Pembayaran dikonfirmasi: {id} ({method})");
        Audit(c, t, user, "pembayaran", $"{id} {method}");
    });

    /// <summary>Perubahan stok manual: positif = barang diterima, negatif = dikeluarkan.</summary>
    public Task AdjustStockAsync(string productId, long qty, string note, string user) => Write((c, t) =>
    {
        if (qty == 0) throw new StoreException("Jumlah tidak boleh 0.");
        if (note.Trim().Length < 3) throw new StoreException("Isi keterangan (pemasok, nomor faktur, atau alasan).");
        var max = Cmd(c, t, "SELECT value FROM settings WHERE key='max:' || $p0", productId).ExecuteScalar() as string;
        if (Exec(c, t, "UPDATE products SET stock=stock+$p1, updated=$p2 WHERE id=$p0 AND stock+$p1>=0", productId, qty, DateTime.UtcNow.ToString("O")) != 1)
            throw new StoreException("Produk tidak ditemukan atau stok menjadi negatif.");
        if (qty > 0 && long.TryParse(max, out var limit) &&
            Convert.ToInt64(Cmd(c, t, "SELECT stock FROM products WHERE id=$p0", productId).ExecuteScalar()) > limit)
            throw new StoreException($"Melebihi stok maksimum ({limit}).");
        Move(c, t, productId, qty, qty > 0 ? "Restock" : "Pengurangan", note.Trim(), user);
        Audit(c, t, user, qty > 0 ? "tambah stok" : "kurangi stok", $"{productId} {qty}: {note}");
        NoteStock(c, t, productId);
    });

    /// <summary>Impor CSV/API. Baris tidak valid dilewati; stok/harga yang kosong tidak diisi perkiraan.</summary>
    public async Task<ImportResult> ImportAsync(IReadOnlyList<ImportRow> rows, string user)
    {
        var existing = (await ProductsAsync()).ToDictionary(p => p.Id);
        var errors = new List<string>();
        var seen = new HashSet<string>();
        int added = 0, updated = 0;
        await Write((c, t) =>
        {
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var id = row.Id?.Trim() ?? "";
                existing.TryGetValue(id, out var old);
                var name = string.IsNullOrWhiteSpace(row.Name) ? old?.Name : row.Name.Trim();
                var category = string.IsNullOrWhiteSpace(row.Category) ? old?.Category : row.Category.Trim();
                var price = row.Price ?? old?.Price;
                var stock = row.Stock ?? old?.Stock ?? 0;
                var expiry = string.IsNullOrWhiteSpace(row.Expiry) ? old?.Expiry ?? "" : row.Expiry.Trim();
                var problem =
                    id.Length is 0 or > 64 || id.Contains(':') || id.Contains('%') ? "kode produk tidak valid" :
                    !seen.Add(id) ? "kode produk ganda" :
                    name is null || name.Length > 120 ? "nama kosong/terlalu panjang" :
                    category is null ? "kategori kosong" :
                    price is null or <= 0 ? "harga kosong/tidak valid" :
                    stock < 0 || row.MinStock < 0 ? "stok negatif" :
                    expiry.Length > 0 && !DateTime.TryParseExact(expiry, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out _)
                        ? "tanggal kedaluwarsa harus yyyy-MM-dd" : null;
                if (problem is not null) { errors.Add($"Baris {i + 1} ({id}): {problem}"); continue; }
                Upsert(c, t, new Product(id, name!, category!, price!.Value, stock, row.Description ?? old?.Description ?? "",
                    // status resep tidak bisa dicabut lewat impor
                    (row.RequiresPrescription ?? false) || (old?.RequiresPrescription ?? false)));
                Exec(c, t, "UPDATE products SET brand=$p1, reg_no=$p2, form=$p3, min_stock=$p4, expiry=$p5 WHERE id=$p0", id,
                    row.Brand ?? old?.Brand ?? "", row.RegistrationNo ?? old?.RegistrationNo ?? "", row.Form ?? old?.Form ?? "",
                    row.MinStock ?? old?.MinStock ?? 5, expiry);
                Exec(c, t, "INSERT OR IGNORE INTO categories VALUES($p0)", category!);
                if (stock != (old?.Stock ?? 0)) Move(c, t, id, stock - (old?.Stock ?? 0), "Impor", "", user);
                if (old is null) { added++; Audit(c, t, user, "tambah produk", $"{id} {name} {price}"); }
                else
                {
                    updated++;
                    if (old.Price != price) Audit(c, t, user, "ubah harga", $"{id}: {old.Price} -> {price}");
                }
            }
        });
        return new ImportResult(added, updated, errors);
    }

    public Task DeleteProductAsync(string id, string user) => Write((c, t) =>
    {
        if (Cmd(c, t, "SELECT 1 FROM settings WHERE key LIKE 'item:%:' || $p0", id).ExecuteScalar() is not null)
            throw new StoreException("Produk sudah punya riwayat penjualan; tidak bisa dihapus. Atur stok menjadi 0.");
        foreach (var table in new[] { "cart", "wishlist", "stock_alerts" }) Exec(c, t, $"DELETE FROM {table} WHERE product_id=$p0", id);
        Exec(c, t, "DELETE FROM products WHERE id=$p0", id);
        Audit(c, t, user, "hapus produk", id);
    });

    public Task SetMaxStockAsync(string productId, long max) => Write((c, t) =>
    {
        if (max <= 0) Exec(c, t, "DELETE FROM settings WHERE key='max:' || $p0", productId);
        else Exec(c, t, "INSERT INTO settings VALUES('max:' || $p0, $p1) ON CONFLICT(key) DO UPDATE SET value=$p1", productId, max.ToString());
    });

    public Task AddCategoryAsync(string name) => Write((c, t) =>
    {
        if (name.Trim().Length < 3) throw new StoreException("Nama kategori minimal 3 huruf.");
        Exec(c, t, "INSERT OR IGNORE INTO categories VALUES($p0)", name.Trim());
    });
    public Task DeleteCategoryAsync(string name) => Write((c, t) =>
    {
        if (Cmd(c, t, "SELECT 1 FROM products WHERE category=$p0", name).ExecuteScalar() is not null)
            throw new StoreException("Kategori masih dipakai produk.");
        Exec(c, t, "DELETE FROM categories WHERE name=$p0", name);
    });

    /// <summary>Obat resep hanya bisa dibuatkan pesanan oleh apoteker setelah memeriksa resep.</summary>
    public async Task<string> DispenseAsync(string productId, long qty, Customer customer, string prescriptionNo, string doctor, string user)
    {
        var p = (await ProductsAsync()).FirstOrDefault(x => x.Id == productId) ?? throw new StoreException("Produk tidak ditemukan.");
        if (!p.RequiresPrescription) throw new StoreException("Produk ini bukan obat resep.");
        if (p.Expired) throw new StoreException("Obat sudah kedaluwarsa.");
        if (qty < 1) throw new StoreException("Jumlah minimal 1.");
        if (customer.Name.Trim().Length < 3 || prescriptionNo.Trim().Length < 3 || doctor.Trim().Length < 3)
            throw new StoreException("Nama pasien, nomor resep, dan nama dokter wajib diisi.");
        var id = "ORD-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        await Write((c, t) =>
        {
            if (Exec(c, t, "UPDATE products SET stock=stock-$p1 WHERE id=$p0 AND stock>=$p1", productId, qty) != 1)
                throw new StoreException("Stok tidak cukup.");
            Exec(c, t, "INSERT INTO orders(id,created,status,name,phone,address,total,items,note) VALUES($p0,$p1,'Awaiting Payment',$p2,$p3,'',$p4,$p5,$p6)",
                id, DateTime.Now.ToString("O"), customer.Name.Trim(), customer.Phone.Trim(), p.Price * qty, $"{qty} × {p.Name}",
                $"Resep {prescriptionNo.Trim()} dr. {doctor.Trim()}, diverifikasi {user}");
            Exec(c, t, "INSERT INTO settings VALUES($p0,$p1)", $"item:{id}:{productId}", qty.ToString());
            Move(c, t, productId, -qty, "Penjualan resep", id, user);
            Audit(c, t, user, "verifikasi resep", $"{id} {p.Name} resep {prescriptionNo}");
            NoteStock(c, t, productId);
        });
        return id;
    }

    // ---- akun ----
    public static readonly string[] Roles = ["Super Admin", "Administrator", "Pharmacist", "Inventory Staff"];

    private static string Hash(string password, byte[] salt) =>
        Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, salt, 210_000, HashAlgorithmName.SHA256, 32));

    public async Task<bool> HasUsersAsync() => (await QueryAsync("SELECT 1 FROM users LIMIT 1")).Count > 0;

    public Task CreateUserAsync(string username, string password, string role, string actor) => Write((c, t) =>
    {
        username = username.Trim().ToLowerInvariant();
        if (username.Length < 3) throw new StoreException("Nama pengguna minimal 3 karakter.");
        if (password.Length < 8) throw new StoreException("Kata sandi minimal 8 karakter.");
        if (!Roles.Contains(role)) throw new StoreException("Pilih peran.");
        if (Cmd(c, t, "SELECT 1 FROM users WHERE username=$p0", username).ExecuteScalar() is not null)
            throw new StoreException("Nama pengguna sudah ada.");
        var salt = RandomNumberGenerator.GetBytes(16);
        Exec(c, t, "INSERT INTO users(username,salt,hash,role) VALUES($p0,$p1,$p2,$p3)", username, Convert.ToBase64String(salt), Hash(password, salt), role);
        Audit(c, t, actor, "buat akun", $"{username} ({role})");
    });

    /// <summary>Terkunci 5 menit setelah 5 kali salah.</summary>
    public async Task<User> LoginAsync(string username, string password)
    {
        username = username.Trim().ToLowerInvariant();
        var row = (await QueryAsync("SELECT salt,hash,role,active,failed,locked FROM users WHERE username=$p0", username)).FirstOrDefault();
        if (row is not null && row[5].Length > 0 && string.CompareOrdinal(row[5], Now()) > 0)
            throw new StoreException("Akun terkunci sementara. Coba lagi beberapa menit.");
        var ok = row is not null && row[3] == "1" && CryptographicOperations.FixedTimeEquals(
            Convert.FromBase64String(row[1]), Convert.FromBase64String(Hash(password, Convert.FromBase64String(row[0]))));
        if (row is not null)
            await Write((c, t) =>
            {
                var failed = ok ? 0 : int.Parse(row[4]) + 1;
                Exec(c, t, "UPDATE users SET failed=$p1, locked=$p2 WHERE username=$p0", username, failed % 5,
                    failed >= 5 ? DateTime.Now.AddMinutes(5).ToString("yyyy-MM-dd HH:mm:ss") : "");
                Audit(c, t, username, ok ? "login" : "login gagal", "");
            });
        return ok ? new User(username, row![2], true) : throw new StoreException("Nama pengguna atau kata sandi salah.");
    }

    public Task SetPasswordAsync(string username, string password, string actor) => Write((c, t) =>
    {
        if (password.Length < 8) throw new StoreException("Kata sandi minimal 8 karakter.");
        var salt = RandomNumberGenerator.GetBytes(16);
        Exec(c, t, "UPDATE users SET salt=$p1, hash=$p2, failed=0, locked='' WHERE username=$p0", username, Convert.ToBase64String(salt), Hash(password, salt));
        Audit(c, t, actor, "ganti kata sandi", username);
    });

    public Task SetUserActiveAsync(string username, bool active, string actor) => Write((c, t) =>
    {
        if (username == actor) throw new StoreException("Tidak bisa menonaktifkan akun sendiri.");
        Exec(c, t, "UPDATE users SET active=$p1, failed=0, locked='' WHERE username=$p0", username, active ? 1 : 0);
        if (Cmd(c, t, "SELECT 1 FROM users WHERE role='Super Admin' AND active=1").ExecuteScalar() is null)
            throw new StoreException("Harus ada minimal satu Super Admin aktif.");
        Audit(c, t, actor, active ? "aktifkan akun" : "nonaktifkan akun", username);
    });
}
