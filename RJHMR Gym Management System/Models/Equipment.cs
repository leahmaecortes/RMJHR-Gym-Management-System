using System.ComponentModel.DataAnnotations;

namespace GymManagement.Models
{
    public class Equipment
    {
        [Key]
        public string Id { get; set; } = $"EQP-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}";

        [Required(ErrorMessage = "Equipment Name is required")]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1")]
        public int Quantity { get; set; } = 1;

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Threshold cannot be negative")]
        public int LowStockThreshold { get; set; } = 2;

        [Required]
        public string Condition { get; set; } = "Good";

        public string? Notes { get; set; }

        // Helper property to check low stock status
        public bool IsLowStock => Quantity <= LowStockThreshold;
    }
}