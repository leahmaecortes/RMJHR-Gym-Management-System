using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RMJHR_Gym_Management_System.Models
{
    // Stores current inventory information for each equipment item
    public class InventoryItem
    {
        [Key]
        [StringLength(20)]
        public string Id { get; set; } = string.Empty;

        // Links inventory record to its equipment
        [Required]
        [StringLength(50)]
        [ForeignKey(nameof(Equipment))]
        public string EquipmentId { get; set; } = string.Empty;

        public Equipment? Equipment { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        // Retained for existing database data and internal compatibility; these
        // fields are intentionally not part of the inventory UI or request forms.
        [StringLength(120)]
        public string StorageLocation { get; set; } = string.Empty;

        [StringLength(500)]
        public string Notes { get; set; } = string.Empty;

        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }

        // Used for concurrency control during updates
        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        // Displays equipment name and calculates current stock status
        public string ItemName => Equipment?.EquipmentName ?? string.Empty;
        public string Status => InventoryStockStatus.Calculate(Quantity, MinimumStockLevel);
        public bool IsLowStock => InventoryStockStatus.IsLowStock(Quantity, MinimumStockLevel);
    }

    // Records all inventory movements such as stock in and stock out
    public class InventoryTransaction
    {
        [Key]
        public long Id { get; set; }

        // Links transaction to inventory item
        [Required]
        [StringLength(20)]
        public string InventoryItemId { get; set; } = string.Empty;

        public InventoryItem? InventoryItem { get; set; }

        [Required]
        [StringLength(120)]
        public string ItemName { get; set; } = string.Empty;

        [Required]
        [StringLength(40)]
        public string Type { get; set; } = string.Empty;

        [Required]
        [Range(0, int.MaxValue)]
        public int Quantity { get; set; }

        public DateTime TransactionDate { get; set; }

        [StringLength(100)]
        public string UserName { get; set; } = string.Empty;

        public int? CreatedByUserId { get; set; }

        public User? CreatedByUser { get; set; }

        [StringLength(120)]
        public string ReferenceNumber { get; set; } = string.Empty;

        [StringLength(120)]
        public string Purpose { get; set; } = string.Empty;

        [StringLength(120)]
        public string IssuedTo { get; set; } = string.Empty;

        [StringLength(500)]
        public string Remarks { get; set; } = string.Empty;

        // Stores remaining balance after transaction
        public int BalanceAfter { get; set; }

        public bool IsVoided { get; set; }

        public DateTime? VoidedAt { get; set; }

        [StringLength(100)]
        public string VoidedBy { get; set; } = string.Empty;
    }

    // Defines available stock-in status values
    public static class StockInStatuses
    {
        public const string Completed = "Completed";
        public const string Voided = "Voided";
    }

    // Stores stock receiving information
    public class StockInHeader
    {
        [Key]
        public long Id { get; set; }

        [Required]
        [StringLength(30)]
        public string StockNumber { get; set; } = string.Empty;

        [Required]
        public DateTime DeliveryDate { get; set; }

        [StringLength(120)]
        public string? Supplier { get; set; }

        [StringLength(120)]
        public string ReferenceNumber { get; set; } = string.Empty;

        [StringLength(500)]
        public string Remarks { get; set; } = string.Empty;

        [StringLength(100)]
        public string CreatedBy { get; set; } = string.Empty;

        public int? CreatedByUserId { get; set; }

        public User? CreatedByUser { get; set; }

        public DateTime CreatedDate { get; set; }

        public DateTime LastUpdated { get; set; }

        [StringLength(30)]
        public string Status { get; set; } = StockInStatuses.Completed;

        public DateTime? VoidedAt { get; set; }

        [StringLength(100)]
        public string VoidedBy { get; set; } = string.Empty;

        // Contains the equipment items included in the stock entry
        public ICollection<StockInItem> Items { get; set; } = new List<StockInItem>();
    }

    // Stores individual items inside a stock-in transaction
    public class StockInItem
    {
        [Key]
        public long Id { get; set; }

        // Links item to stock-in header
        public long StockInHeaderId { get; set; }

        public StockInHeader? StockInHeader { get; set; }

        // Links item to existing inventory record
        [Required]
        [StringLength(20)]
        public string InventoryItemId { get; set; } = string.Empty;

        public InventoryItem? InventoryItem { get; set; }

        [Required]
        [StringLength(50)]
        public string EquipmentId { get; set; } = string.Empty;

        public Equipment? Equipment { get; set; }

        // Stores equipment details at time of stock entry
        [Required]
        [StringLength(120)]
        public string EquipmentNameSnapshot { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue)]
        public int Quantity { get; set; }

        public int BalanceAfter { get; set; }
    }

    // Form model used when creating inventory items
    public class InventoryItemForm
    {
        [Required]
        [StringLength(50)]
        public string EquipmentId { get; set; } = string.Empty;

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Stock level cannot be negative")]
        public int MinimumStockLevel { get; set; }

        public string Id { get; set; } = string.Empty;
    }

    // Form model used when editing inventory quantity
    public class InventoryEditForm
    {
        public string Id { get; set; } = string.Empty;

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity cannot be negative")]
        public int Quantity { get; set; }
    }

    // Form model for adding stock quantity
    public class InventoryStockInItemForm
    {
        [Required]
        public string ItemId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity added must be at least 1")]
        public int QuantityAdded { get; set; }
    }

    // Form model for stock receiving process
    public class InventoryStockInForm
    {
        [StringLength(30)]
        public string? StockNumber { get; set; }

        [Required(ErrorMessage = "Delivery date is required.")]
        public DateTime DeliveryDate { get; set; }

        [StringLength(120)]
        public string? Supplier { get; set; }

        public List<InventoryStockInItemForm> Items { get; set; } = new();
    }

    // Form model for removing stock
    public class InventoryStockOutForm
    {
        [Required]
        public string ItemId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity removed must be at least 1")]
        public int QuantityRemoved { get; set; }

    }

    // Form model for inventory adjustment requiring authorization
    public class InventoryAdjustmentForm
    {
        [Required(ErrorMessage = "Select a stock number.")]
        [StringLength(120)]
        public string StockNumber { get; set; } = string.Empty;

        [StringLength(40)]
        public string TransactionType { get; set; } = string.Empty;

        [Required(ErrorMessage = "Delivery date is required.")]
        public DateTime DeliveryDate { get; set; }

        [StringLength(120)]
        public string? Supplier { get; set; }

        public List<InventoryAdjustmentItemForm> Items { get; set; } = new();

        public string ItemId { get; set; } = string.Empty;

        public string AdjustmentType { get; set; } = "SetExactQuantity";

        public int AdjustmentQuantity { get; set; }

        [StringLength(32)]
        [RegularExpression(@"^\d*$", ErrorMessage = "PIN must contain digits only.")]

        // Administrator verification for sensitive adjustments
        public string AdministratorPin { get; set; } = string.Empty;
    }

    // Stores individual adjustment items
    public class InventoryAdjustmentItemForm
    {
        [Required]
        public string InventoryItemId { get; set; } = string.Empty;

        [Required]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1.")]
        public int Quantity { get; set; }
    }

    public sealed record AdjustmentStockItemOption(
        string InventoryItemId,
        string EquipmentId,
        string EquipmentName,
        string Description,
        int CurrentQuantity);

    public sealed record AdjustmentStockNumberOption(
        string StockNumber,
        string TransactionType,
        DateTime TransactionDate,
        IReadOnlyList<AdjustmentStockItemOption> Items);

    public sealed record AdjustmentAuthorizationContext(
        bool IsAdministrator,
        bool RequiresAdministratorPin,
        string InitiatedBy,
        int? InitiatedByUserId,
        string? AdministratorPin);
}
