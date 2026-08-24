using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

// Stores payment and membership details for walk-in customers
public class WalkInTransaction
{
    public int Id { get; set; }

    // Links walk-in transaction to its payment record
    public int PaymentId { get; set; }

    public Payment? Payment { get; set; }

    // Links walk-in transaction to the selected membership plan
    public int MembershipTypeId { get; set; }

    public MembershipType? MembershipType { get; set; }

    [Required, MaxLength(100)]
    public string CustomerName { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? ContactNumber { get; set; }

    public DateTime WalkInDate { get; set; }

    // Stores membership plan details at the time of purchase
    [Required, MaxLength(100)]
    public string WalkInPlanNameSnapshot { get; set; } = string.Empty;

    public decimal PriceSnapshot { get; set; }

    public decimal AmountPaid { get; set; }

    public DateTime CreatedAt { get; set; }

    // Records the user who processed the transaction
    [MaxLength(100)]
    public string ProcessedByUserId { get; set; } = string.Empty;
}
