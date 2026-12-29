namespace MedicalStore.Core;

public record Product(string Id, string Name, string Category, long Price, long Stock, string Description, bool RequiresPrescription);
public record CartLine(Product Product, long Qty)
{
    public long Subtotal => Product.Price * Qty;
}
public record Customer(string Name, string Phone, string Address);
public record Order(string Id, DateTime CreatedAt, string Status, Customer Customer, long Total, string Items);

/// <summary>Kesalahan yang pesannya aman ditampilkan kepada pengguna.</summary>
public class StoreException(string message) : Exception(message);

public static class Format
{
    public static string Rupiah(long value) =>
        "Rp" + value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
}
