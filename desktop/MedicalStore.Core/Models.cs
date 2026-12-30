namespace MedicalStore.Core;

public record Product(string Id, string Name, string Category, long Price, long Stock, string Description, bool RequiresPrescription,
    long Reserved = 0, string UpdatedAt = "")
{
    public const long LowStockLimit = 5;
    public string StockStatus => Stock <= 0 ? "Out of Stock" : Stock <= LowStockLimit ? "Low Stock" : "In Stock";
}
public record CartLine(Product Product, long Qty)
{
    public long Subtotal => Product.Price * Qty;
}
public record Customer(string Name, string Phone, string Address);
public record Order(string Id, DateTime CreatedAt, string Status, Customer Customer, long Total, string Items,
    string PaymentMethod = "Bayar di tempat");
public record Preorder(string Id, string ProductId, string ProductName, long Qty, string Contact, string CreatedAt);

/// <summary>Kesalahan yang pesannya aman ditampilkan kepada pengguna.</summary>
public class StoreException(string message) : Exception(message);

public static class Format
{
    public static string Rupiah(long value) =>
        "Rp" + value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
}
