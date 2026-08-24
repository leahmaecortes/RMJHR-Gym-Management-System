namespace RMJHR_Gym_Management_System.Models
{
    // Stores payment transactions for memberships and walk-in customers
    public class Payment
    {
        public int Id { get; set; }

        // Links payment to a registered member when applicable
        public int? MemberId { get; set; }

        public Member? Member { get; set; }

        public string? CustomerName { get; set; }

        public string? ContactNumber { get; set; }

        public decimal Amount { get; set; }

        // Stores cash payment details and calculated change
        public decimal CashReceived { get; set; }

        public decimal ChangeAmount { get; set; }

        public string PaymentType { get; set; } = "";

        public string? GCashReferenceNumber { get; set; }

        // Links payment to the selected membership plan
        public int? MembershipTypeId { get; set; }

        public MembershipType? MembershipType { get; set; }

        // Links payment to the member's membership record
        public long? MemberMembershipId { get; set; }

        public MemberMembership? MemberMembership { get; set; }

        // Stores membership details at the time of payment
        public string MembershipTypeNameSnapshot { get; set; } = "";

        public decimal PriceSnapshot { get; set; }

        public DateTime PaymentDate { get; set; }

        // Tracks payment completion status
        public string Status { get; set; } = "Paid";

        public string ProcessedByUserId { get; set; } = "";
    }
}

