using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RMJHR_Gym_Management_System.Models;

// Stores predefined repair actions used for equipment status tracking
public static class EquipmentRepairActionTypes
{
    public const string SentToRepair = "SentToRepair";
    public const string Repaired = "Repaired";
    public const string Damaged = "Damaged";
    public const string Broken = "Broken";
}

public class EquipmentRepairHistory
{
    [Key]
    public long RepairHistoryId { get; set; }

    // Links the repair record to the related equipment
    [Required, StringLength(50)]
    [ForeignKey(nameof(Equipment))]
    public string EquipmentId { get; set; } = string.Empty;

    // Describes the repair action performed
    [Required, StringLength(30)]
    public string ActionType { get; set; } = string.Empty;

    // Stores equipment name at the time of the repair
    [Required, StringLength(120)]
    public string EquipmentNameSnapshot { get; set; } = string.Empty;

    // Number of equipment units affected
    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    // Stores equipment status before and after the action
    [Required, StringLength(30)]
    public string PreviousStatus { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string NewStatus { get; set; } = string.Empty;

    // Additional notes about the repair
    [StringLength(500)]
    public string Remarks { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; }

    // Records who created the repair history
    [StringLength(120)]
    public string CreatedBy { get; set; } = string.Empty;

    public int? CreatedByUserId { get; set; }

    public User? CreatedByUser { get; set; }

    // Navigation property for related equipment
    public Equipment? Equipment { get; set; }
}
