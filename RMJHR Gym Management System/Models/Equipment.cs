using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models
{
    // Stores the available equipment status values
    public static class EquipmentStatuses
    {
        public const string Active = "Active";
        public const string UnderRepair = "Under Repair";
        public const string Damaged = "Damaged";
        public const string Broken = "Broken";
        public const string GoodCondition = "Good Condition";
    }

    // Stores equipment information and manages equipment quantity status
    public class Equipment
    {
        [Key]
        [StringLength(50)]
        public string EquipmentId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Equipment Name is required")]
        [StringLength(120)]
        public string EquipmentName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Category is required.")]
        public int CategoryId { get; set; }

        // Gets the category information of this equipment
        public EquipmentCategory Category { get; set; } = null!;

        [StringLength(80)]
        public string SerialNumber { get; set; } = string.Empty;

        [StringLength(80)]
        public string AssetNumber { get; set; } = string.Empty;

        // Stores the total number of equipment available in the system
        [Range(0, int.MaxValue)]
        public int TotalQuantity { get; set; }
        // Stores the equipment that can currently be used
        [Range(0, int.MaxValue)]
        public int AvailableQuantity { get; set; }
        // Stores the equipment currently being repaired
        [Range(0, int.MaxValue)]
        public int UnderRepairQuantity { get; set; }
        // Stores the damaged equipment count
        [Range(0, int.MaxValue)]
        public int DamagedQuantity { get; set; }
        // Stores the broken equipment count
        [Range(0, int.MaxValue)]
        public int BrokenQuantity { get; set; }

        // Used by EF Core to track changes and prevent update conflicts
        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        [StringLength(200)]
        public string? Description { get; set; }
        public string Status { get; set; } = EquipmentStatuses.Active;
        public DateTime? PurchaseDate { get; set; }
        public string Location { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string Image { get; set; } = string.Empty;

        // Automatically determines equipment condition based on quantity status
        // This prevents condition and quantity data from becoming different
        public string Condition => UnderRepairQuantity > 0
            ? EquipmentStatuses.UnderRepair
            : DamagedQuantity > 0
                ? EquipmentStatuses.Damaged
                : TotalQuantity == 0 && BrokenQuantity > 0
                    ? EquipmentStatuses.Broken
                    : EquipmentStatuses.GoodCondition;

        // Gets the related inventory record
        public InventoryItem? InventoryItem { get; set; }

        // Stores the repair history records of this equipment
        public ICollection<EquipmentRepairHistory> RepairHistory { get; set; } = new List<EquipmentRepairHistory>();

        // Creates the initial inventory values when equipment is added
        public void InitializeInventory(int totalQuantity)
        {
            if (totalQuantity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalQuantity), "Total quantity cannot be negative.");
            }

            TotalQuantity = totalQuantity;
            AvailableQuantity = totalQuantity;
            UnderRepairQuantity = 0;
            DamagedQuantity = 0;
            BrokenQuantity = 0;
            // Updates the equipment status based on the new quantity
            UpdateStatusFromInventory();
        }

        // Updates total quantity while keeping repair and damaged quantities correct
        public void SetTotalQuantityFromInventory(int totalQuantity)
        {
            if (totalQuantity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalQuantity), "Total quantity cannot be negative.");
            }
            // Calculates equipment that cannot be used
            var unavailableQuantity = (long)UnderRepairQuantity + DamagedQuantity;
            if ((long)totalQuantity < unavailableQuantity)
            {
                throw new InvalidOperationException("Total quantity cannot be less than equipment already under repair or damaged.");
            }
            // Updates available quantity after removing unavailable items
            AvailableQuantity = (int)(totalQuantity - unavailableQuantity);
            TotalQuantity = totalQuantity;
            // Updates status after quantity changes
            UpdateStatusFromInventory();
        }

        // Updates equipment status based on current inventory condition
        public void UpdateStatusFromInventory()
        {
            Status = UnderRepairQuantity > 0
                ? EquipmentStatuses.UnderRepair
                : DamagedQuantity > 0
                    ? EquipmentStatuses.Damaged
                    : TotalQuantity == 0 && BrokenQuantity > 0
                        ? EquipmentStatuses.Broken
                        : EquipmentStatuses.Active;
        }

        // Checks if all equipment quantity values are valid.
        // Total quantity must match the sum of available, repair, and damaged items
        public bool HasValidInventoryTotals =>
            TotalQuantity >= 0 &&
            AvailableQuantity >= 0 &&
            UnderRepairQuantity >= 0 &&
            DamagedQuantity >= 0 &&
            BrokenQuantity >= 0 &&
            (long)TotalQuantity == (long)AvailableQuantity + UnderRepairQuantity + DamagedQuantity;
    }
}
