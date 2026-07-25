using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RJHMR_Gym_Management_System.Models;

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

    [Required, StringLength(50)]
    [ForeignKey(nameof(Equipment))]
    public string EquipmentId { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string ActionType { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string EquipmentNameSnapshot { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Required, StringLength(30)]
    public string PreviousStatus { get; set; } = string.Empty;

    [Required, StringLength(30)]
    public string NewStatus { get; set; } = string.Empty;

    [StringLength(500)]
    public string Remarks { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    [StringLength(120)]
    public string CreatedBy { get; set; } = string.Empty;

    public Equipment? Equipment { get; set; }
}
