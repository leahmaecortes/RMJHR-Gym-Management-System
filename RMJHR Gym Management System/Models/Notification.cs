namespace RMJHR_Gym_Management_System.Models
{
    // Stores system notifications and their read status
    public class Notification
    {
        public int Id { get; set; }

        // Notification heading
        public string Title { get; set; } = "";

        // Notification message content
        public string Message { get; set; } = "";

        // Tracks whether the notification has been viewed
        public bool IsRead { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}
