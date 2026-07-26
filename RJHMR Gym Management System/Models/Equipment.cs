using System.ComponentModel.DataAnnotations;

namespace RJHMR_Gym_Management_System.Models
{
    public static class EquipmentStatuses
    {
        public const string Active = "Active";
        public const string UnderRepair = "Under Repair";
        public const string Damaged = "Damaged";
        public const string Broken = "Broken";
        public const string GoodCondition = "Good Condition";
    }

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

        public EquipmentCategory Category { get; set; } = null!;

        [StringLength(80)]
        public string SerialNumber { get; set; } = string.Empty;

        [StringLength(80)]
        public string AssetNumber { get; set; } = string.Empty;

        [Range(0, int.MaxValue)]
        public int TotalQuantity { get; set; }

        [Range(0, int.MaxValue)]
        public int AvailableQuantity { get; set; }

        [Range(0, int.MaxValue)]
        public int UnderRepairQuantity { get; set; }

        [Range(0, int.MaxValue)]
        public int DamagedQuantity { get; set; }

        [Range(0, int.MaxValue)]
        public int BrokenQuantity { get; set; }

        [Timestamp]
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();

        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        [StringLength(200)]
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = EquipmentStatuses.Active;
        public DateTime? PurchaseDate { get; set; }
        public string Location { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string Image { get; set; } = string.Empty;

        // Condition is derived from the quantity buckets. Keeping it computed
        // prevents the status and quantity totals from drifting apart.
        public string Condition => UnderRepairQuantity > 0
            ? EquipmentStatuses.UnderRepair
            : DamagedQuantity > 0
                ? EquipmentStatuses.Damaged
                : TotalQuantity == 0 && BrokenQuantity > 0
                    ? EquipmentStatuses.Broken
                    : EquipmentStatuses.GoodCondition;

        public InventoryItem? InventoryItem { get; set; }

        public ICollection<EquipmentRepairHistory> RepairHistory { get; set; } = new List<EquipmentRepairHistory>();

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
            UpdateStatusFromInventory();
        }

        public void SetTotalQuantityFromInventory(int totalQuantity)
        {
            if (totalQuantity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalQuantity), "Total quantity cannot be negative.");
            }

            var unavailableQuantity = (long)UnderRepairQuantity + DamagedQuantity;
            if ((long)totalQuantity < unavailableQuantity)
            {
                throw new InvalidOperationException("Total quantity cannot be less than equipment already under repair or damaged.");
            }

            AvailableQuantity = (int)(totalQuantity - unavailableQuantity);
            TotalQuantity = totalQuantity;
            UpdateStatusFromInventory();
        }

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

        public bool HasValidInventoryTotals =>
            TotalQuantity >= 0 &&
            AvailableQuantity >= 0 &&
            UnderRepairQuantity >= 0 &&
            DamagedQuantity >= 0 &&
            BrokenQuantity >= 0 &&
            (long)TotalQuantity == (long)AvailableQuantity + UnderRepairQuantity + DamagedQuantity;
    }
}
