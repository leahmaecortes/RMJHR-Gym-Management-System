namespace RJHMR_Gym_Management_System.Models
{
    public class Payment
    {
        public int Id { get; set; }

        public int MemberId { get; set; }

        public Member? Member { get; set; }

        public decimal Amount { get; set; }

        public string PaymentType { get; set; } = "";

        public DateTime PaymentDate { get; set; } = DateTime.Now;

        public string Status { get; set; } = "Paid";
    }
}
