
namespace RMJHR_Gym_Management_System.Models
{
    public static class AttendanceTypes
    {
        public const string Member = "Member";
        public const string WalkIn = "WalkIn";

        public static readonly string[] All = [Member, WalkIn];

        public static string Display(string? value) => value switch
        {
            WalkIn => "Walk-In",
            Member => "Member",
            _ => value ?? string.Empty
        };
    }

    public class Attendance
    {
        public int Id { get; set; }

        public int? MemberId { get; set; }

        public Member? Member { get; set; }

        public string AttendanceType { get; set; } = AttendanceTypes.Member;

        public string? WalkInName { get; set; }

        public DateTime CheckInDateTime { get; set; } = DateTime.Now;

        public DateTime Date { get; set; } = DateTime.Today;

        public TimeSpan TimeIn { get; set; }

        public TimeSpan? TimeOut { get; set; }

        public string? RecordedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
