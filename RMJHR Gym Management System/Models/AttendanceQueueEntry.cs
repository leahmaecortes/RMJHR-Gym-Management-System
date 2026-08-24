using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

// Stores the available status options for the attendance queue
public static class AttendanceQueueStatuses
{
    // Customer is waiting in the queue
    public const string Waiting = "Waiting";
    // Customer is currently being served
    public const string Serving = "Serving";
    // Customer service is completed
    public const string Completed = "Completed";
    // Customer queue entry was cancelled
    public const string Cancelled = "Cancelled";
    // List of active queue statuses
    public static readonly string[] Active = [Waiting, Serving];
}

// Stores the attendance queue information for members and walk-in customers
public class AttendanceQueueEntry
{
    // Unique ID of the queue entry
    public int Id { get; set; }

    // Defines if the entry is for a member or walk-in customer
    [Required, MaxLength(20)]
    public string EntryType { get; set; } = AttendanceTypes.Member;

    // Stores the member ID if the customer is a registered member
    public int? MemberId { get; set; }

    // Gets the member details
    public Member? Member { get; set; }

    // Stores the walk-in transaction ID if applicable
    public int? WalkInTransactionId { get; set; }

    // Gets the walk-in transaction details
    public WalkInTransaction? WalkInTransaction { get; set; }

    // Stores the name displayed in the queue
    [Required, MaxLength(120)]
    public string DisplayName { get; set; } = string.Empty;

    // Stores the reference code for the queue entry
    [MaxLength(80)]
    public string ReferenceCode { get; set; } = string.Empty;

    // Stores the membership plan name
    [MaxLength(100)]
    public string PlanName { get; set; } = string.Empty;

    // Stores the current queue status
    [Required, MaxLength(20)]
    public string Status { get; set; } = AttendanceQueueStatuses.Waiting;

    // Stores when the customer joined the queue
    public DateTime QueuedAt { get; set; }

    // Stores when the customer started being served
    public DateTime? ServedAt { get; set; }

    // Stores when the service was completed
    public DateTime? CompletedAt { get; set; }

    // Stores when the queue entry was cancelled
    public DateTime? CancelledAt { get; set; }

    // Stores the related attendance ID
    public int? AttendanceId { get; set; }

    // Gets the attendance details
    public Attendance? Attendance { get; set; }

    // Stores the user who created the queue entry
    [Required, MaxLength(100)]
    public string CreatedBy { get; set; } = string.Empty;

    // Stores the user who last updated the queue entry
    [MaxLength(100)]
    public string? UpdatedBy { get; set; }
}
