
namespace RMJHR_Gym_Management_System.Models
{
    // Stores the available attendance types
    public static class AttendanceTypes
    {
        // Attendance para sa registered gym member
        public const string Member = "Member";
        // Attendance para sa customer nga walk-in lang
        public const string WalkIn = "WalkIn";

        // List of all attendance types.
        public static readonly string[] All = [Member, WalkIn];

        // Kini nga method mag-convert sa internal value ngadto sa mas klaro nga display name
        public static string Display(string? value) => value switch
        {
            // Shows WalkIn as Walk-In in the UI
            WalkIn => "Walk-In",
            // Shows Member as Member in the UI
            Member => "Member",

            // Returns the original value if no match is found
            _ => value ?? string.Empty
        };
    }

    // Stores attendance records of members and walk-in customers
    public class Attendance
    {
        // Unique ID of the attendance record
        public int Id { get; set; }

        // Optional member ID for registered members
        public int? MemberId { get; set; }

        // Gets the member details.
        public Member? Member { get; set; }

        // Defines if the attendance is Member or WalkIn
        public string AttendanceType { get; set; } = AttendanceTypes.Member;

        // Stores the name of walk-in customers
        public string? WalkInName { get; set; }

        // Stores the exact check-in date and time
        public DateTime CheckInDateTime { get; set; }

        // Stores the attendance date
        public DateTime Date { get; set; }

        // Stores the check-in time
        public TimeSpan TimeIn { get; set; }

        // Stores the check-out time
        public TimeSpan? TimeOut { get; set; }

        // Stores the user who recorded the attendance
        public string? RecordedByUserId { get; set; }

        // Stores when the record was created
        public DateTime CreatedAt { get; set; }
    }
}
