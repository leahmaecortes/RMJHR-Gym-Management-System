namespace RJHMR_Gym_Management_System.Models
{
    public class Attendance
    {
        public int Id { get; set; }

        public int MemberId { get; set; }

        public Member? Member { get; set; }

        public DateTime Date { get; set; } = DateTime.Today;

        public TimeSpan TimeIn { get; set; }

        public TimeSpan? TimeOut { get; set; }
    }
}
