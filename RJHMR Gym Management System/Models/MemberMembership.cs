using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

public static class MembershipStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";
    public const string NearExpiry = "Near Expiry";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";
    public const string PendingPayment = "Pending Payment";
    public const string Scheduled = "Scheduled";
    public const string WalkInCompleted = "Walk-in Completed";
}

public class MemberMembership
{
    public long Id { get; set; }

    public int MemberId { get; set; }

    public Member? Member { get; set; }

    public int MembershipTypeId { get; set; }

    public MembershipType? MembershipType { get; set; }

    [Required, MaxLength(100)]
    public string MembershipTypeNameSnapshot { get; set; } = string.Empty;

    public decimal PriceSnapshot { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime ExpirationDate { get; set; }

    [Required, MaxLength(40)]
    public string Status { get; set; } = MembershipStatuses.Active;

    public decimal AmountPaid { get; set; }

    [Required, MaxLength(40)]
    public string PaymentStatus { get; set; } = "Paid";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    [MaxLength(100)]
    public string? CreatedByUserId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? CancelledAt { get; set; }

    [MaxLength(500)]
    public string? CancellationReason { get; set; }
}



