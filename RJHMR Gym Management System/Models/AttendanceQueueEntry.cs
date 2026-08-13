using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

public static class AttendanceQueueStatuses
{
    public const string Waiting = "Waiting";
    public const string Serving = "Serving";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] Active = [Waiting, Serving];
}

public class AttendanceQueueEntry
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string EntryType { get; set; } = AttendanceTypes.Member;

    public int? MemberId { get; set; }

    public Member? Member { get; set; }

    public int? WalkInTransactionId { get; set; }

    public WalkInTransaction? WalkInTransaction { get; set; }

    [Required, MaxLength(120)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(80)]
    public string ReferenceCode { get; set; } = string.Empty;

    [MaxLength(100)]
    public string PlanName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Status { get; set; } = AttendanceQueueStatuses.Waiting;

    public DateTime QueuedAt { get; set; } = DateTime.Now;

    public DateTime? ServedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public int? AttendanceId { get; set; }

    public Attendance? Attendance { get; set; }

    [Required, MaxLength(100)]
    public string CreatedBy { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? UpdatedBy { get; set; }
}
