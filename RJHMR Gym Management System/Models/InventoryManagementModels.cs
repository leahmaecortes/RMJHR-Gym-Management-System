using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GymManagement.Models
{
    public class InventoryCategory
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

    public class InventorySupplier
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(120)]
        public string SupplierName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string ContactPerson { get; set; } = string.Empty;

        [Required]
        [Phone]
        [StringLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(120)]
        public string Email { get; set; } = string.Empty;

        [StringLength(250)]
        public string Address { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }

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
        public int CategoryId { get; set; }

        public InventoryCategory? Category { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }

        [Required]
        [StringLength(30)]
        public string Unit { get; set; } = "pcs";

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Minimum stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Cost cannot be negative")]
        public decimal Cost { get; set; }

        [Required]
        public int SupplierId { get; set; }

        public InventorySupplier? Supplier { get; set; }

        [Required]
        [StringLength(120)]
        public string StorageLocation { get; set; } = string.Empty;

        [StringLength(500)]
        public string Notes { get; set; } = string.Empty;

        public bool IsDeleted { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public DateTime? DeletedAt { get; set; }

        public string ItemName => Equipment?.Name ?? string.Empty;
        public string Brand => Equipment?.Brand ?? string.Empty;
        public string Description => Equipment?.Description ?? string.Empty;
        public string Status => Quantity <= 0 ? "Out of Stock" : Quantity <= MinimumStockLevel ? "Low Stock" : "In Stock";
        public decimal TotalValue => Cost * Quantity;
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
        public string SupplierName { get; set; } = string.Empty;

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
        public int? CategoryId { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }

        [Required]
        [StringLength(30)]
        public string Unit { get; set; } = "pcs";

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Minimum stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        [Required]
        [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Cost cannot be negative")]
        public decimal Cost { get; set; }

        [Required]
        public int? SupplierId { get; set; }

        [Required]
        [StringLength(120)]
        public string StorageLocation { get; set; } = string.Empty;

        [StringLength(500)]
        public string Notes { get; set; } = string.Empty;

        public string Id { get; set; } = string.Empty;
    }

    public class InventoryCategoryForm
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(250)]
        public string Description { get; set; } = string.Empty;
    }

    public class InventorySupplierForm
    {
        public int Id { get; set; }

        [Required]
        [StringLength(120)]
        public string SupplierName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string ContactPerson { get; set; } = string.Empty;

        [Required]
        [Phone]
        [StringLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(120)]
        public string Email { get; set; } = string.Empty;

        [StringLength(250)]
        public string Address { get; set; } = string.Empty;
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

        [StringLength(120)]
        public string Supplier { get; set; } = string.Empty;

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
