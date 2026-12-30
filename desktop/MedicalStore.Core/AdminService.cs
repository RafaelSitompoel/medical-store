namespace MedicalStore.Core;

public enum Permission { Dashboard, Products, Stock, Orders, Customers, Payments, Prescription, Sync, Reports, Accounts, Settings }

/// <summary>Sesi admin dan pemeriksaan hak akses. Sesi berakhir setelah 15 menit tanpa aktivitas.</summary>
public class AdminService(StoreRepository repository)
{
    private DateTime _lastUse;
    public User? Current { get; private set; }

    public static bool Allows(string role, Permission p) => role switch
    {
        "Super Admin" => true,
        "Administrator" => p is not (Permission.Accounts or Permission.Prescription), // resep hanya apoteker
        "Pharmacist" => p is Permission.Dashboard or Permission.Products or Permission.Orders or Permission.Prescription,
        "Inventory Staff" => p is Permission.Dashboard or Permission.Products or Permission.Stock,
        _ => false,
    };

    public async Task LoginAsync(string username, string password)
    {
        Current = await repository.LoginAsync(username, password);
        _lastUse = DateTime.UtcNow;
    }

    public void Logout() => Current = null;

    /// <summary>Dipanggil sebelum setiap aksi admin; mengembalikan nama pengguna untuk audit.</summary>
    public string Require(Permission permission)
    {
        if (Current is null || DateTime.UtcNow - _lastUse > TimeSpan.FromMinutes(15))
        {
            Current = null;
            throw new StoreException("Sesi berakhir. Silakan login lagi.");
        }
        if (!Allows(Current.Role, permission)) throw new StoreException($"Peran {Current.Role} tidak memiliki izin ini.");
        _lastUse = DateTime.UtcNow;
        return Current.Username;
    }
}
