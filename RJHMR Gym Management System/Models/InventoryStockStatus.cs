namespace RMJHR_Gym_Management_System.Models;

public static class InventoryStockStatus
{
    public const string InStock = "In Stock";
    public const string LowStock = "Low Stock";
    public const string OutOfStock = "Out of Stock";

    public static string Calculate(int quantity, int stockLevel)
    {
        if (quantity <= 0) return OutOfStock;
        return quantity < stockLevel ? LowStock : InStock;
    }

    public static bool IsLowStock(int quantity, int stockLevel) =>
        Calculate(quantity, stockLevel) == LowStock;

    public static bool IsOutOfStock(int quantity, int stockLevel) =>
        Calculate(quantity, stockLevel) == OutOfStock;

    public static bool IsInStock(int quantity, int stockLevel) =>
        Calculate(quantity, stockLevel) == InStock;

    public static bool Matches(int quantity, int stockLevel, string? status) =>
        string.IsNullOrWhiteSpace(status) ||
        status.Equals("All", StringComparison.OrdinalIgnoreCase) ||
        Calculate(quantity, stockLevel).Equals(status.Trim(), StringComparison.OrdinalIgnoreCase);
}
