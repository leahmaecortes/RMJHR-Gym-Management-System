namespace RMJHR_Gym_Management_System.Models;

// Handles inventory stock status calculation and checking
public static class InventoryStockStatus
{
    public const string InStock = "In Stock";
    public const string LowStock = "Low Stock";
    public const string OutOfStock = "Out of Stock";

    // Determines current stock status based on quantity and minimum level
    public static string Calculate(int quantity, int stockLevel)
    {
        if (quantity <= 0) return OutOfStock;
        return quantity < stockLevel ? LowStock : InStock;
    }

    // Checks if inventory is below the required stock level
    public static bool IsLowStock(int quantity, int stockLevel) =>
        Calculate(quantity, stockLevel) == LowStock;

    // Checks if inventory has no available stock
    public static bool IsOutOfStock(int quantity, int stockLevel) =>
        Calculate(quantity, stockLevel) == OutOfStock;

    // Checks if inventory has sufficient stock
    public static bool IsInStock(int quantity, int stockLevel) =>
        Calculate(quantity, stockLevel) == InStock;

    // Filters inventory items based on selected stock status
    public static bool Matches(int quantity, int stockLevel, string? status) =>
        string.IsNullOrWhiteSpace(status) ||
        status.Equals("All", StringComparison.OrdinalIgnoreCase) ||
        Calculate(quantity, stockLevel).Equals(status.Trim(), StringComparison.OrdinalIgnoreCase);
}
