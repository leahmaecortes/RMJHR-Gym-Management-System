using System.ComponentModel.DataAnnotations;

namespace RJHMR_Gym_Management_System.Models;

public class WalkInTransaction
{
    public int Id { get; set; }

    public int PaymentId { get; set; }

    public Payment? Payment { get; set; }

    public int MembershipTypeId { get; set; }

    public MembershipType? MembershipType { get; set; }

    [Required, MaxLength(100)]
    public string CustomerName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? ContactNumber { get; set; }

    public DateTime WalkInDate { get; set; }

    [Required, MaxLength(100)]
    public string WalkInPlanNameSnapshot { get; set; } = string.Empty;

    public decimal PriceSnapshot { get; set; }

    public decimal AmountPaid { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(100)]
    public string ProcessedByUserId { get; set; } = string.Empty;
}
