using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RJHMR_Gym_Management_System.Models
{
    public class InventoryItem
    {
        [Key]
        [StringLength(20)]
        public string Id { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        [ForeignKey(nameof(Equipment))]
        public string EquipmentId { get; set; } = string.Empty;

        public Equipment? Equipment { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Minimum stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        [StringLength(120)]
        public string StorageLocation { get; set; } = string.Empty;

        [StringLength(500)]
        public string Notes { get; set; } = string.Empty;

        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public DateTime? DeletedAt { get; set; }

        public string ItemName => Equipment?.Name ?? string.Empty;
        public string Status => Quantity <= 0 ? "Out of Stock" : Quantity <= MinimumStockLevel ? "Low Stock" : "In Stock";
        public bool IsLowStock => Status == "Low Stock";
    }

    public class InventoryTransaction
    {
        [Key]
        public long Id { get; set; }

        [Required]
        [StringLength(20)]
        public string InventoryItemId { get; set; } = string.Empty;

        public InventoryItem? InventoryItem { get; set; }

        [Required]
        [StringLength(120)]
        public string ItemName { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string Type { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }

        public DateTime TransactionDate { get; set; } = DateTime.Now;

        [StringLength(100)]
        public string UserName { get; set; } = string.Empty;

        [StringLength(120)]
        public string ReferenceNumber { get; set; } = string.Empty;

        [StringLength(120)]
        public string Purpose { get; set; } = string.Empty;

        [StringLength(120)]
        public string IssuedTo { get; set; } = string.Empty;

        [StringLength(500)]
        public string Remarks { get; set; } = string.Empty;

        public int BalanceAfter { get; set; }
    }

    public class InventoryItemForm
    {
        [Required]
        [StringLength(20)]
        public string EquipmentId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
        public int Quantity { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Minimum stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        [StringLength(120)]
        public string? StorageLocation { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Notes { get; set; } = string.Empty;

        public string Id { get; set; } = string.Empty;
    }

    public class InventoryEditForm
    {
        public string Id { get; set; } = string.Empty;

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Minimum stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        [StringLength(120)]
        public string StorageLocation { get; set; } = string.Empty;

        [StringLength(500)]
        public string Notes { get; set; } = string.Empty;
    }

    public class InventoryStockInForm
    {
        [Required]
        public string ItemId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity added must be at least 1")]
        public int QuantityAdded { get; set; }

        [Required]
        public DateTime Date { get; set; } = DateTime.Today;

        [StringLength(80)]
        public string ReferenceNumber { get; set; } = string.Empty;

        [StringLength(500)]
        public string Remarks { get; set; } = string.Empty;
    }

    public class InventoryStockOutForm
    {
        [Required]
        public string ItemId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity removed must be at least 1")]
        public int QuantityRemoved { get; set; }

        [Required]
        public DateTime Date { get; set; } = DateTime.Today;

        [StringLength(120)]
        public string Purpose { get; set; } = string.Empty;

        [StringLength(120)]
        public string IssuedTo { get; set; } = string.Empty;

        [StringLength(500)]
        public string Remarks { get; set; } = string.Empty;
    }

    public class InventoryAdjustmentForm
    {
        [Required]
        public string ItemId { get; set; } = string.Empty;

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Adjusted quantity cannot be negative")]
        public int NewQuantity { get; set; }

        [Required]
        public DateTime Date { get; set; } = DateTime.Today;

        [StringLength(500)]
        public string Remarks { get; set; } = string.Empty;
    }
}
