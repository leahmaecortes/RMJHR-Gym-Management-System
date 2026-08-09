namespace RJHMR_Gym_Management_System.Models
{
    public class Payment
    {
        public int Id { get; set; }

        public int? MemberId { get; set; }

        public Member? Member { get; set; }

        public string? CustomerName { get; set; }

        public string? ContactNumber { get; set; }

        public decimal Amount { get; set; }

        public decimal CashReceived { get; set; }

        public decimal ChangeAmount { get; set; }

        public string PaymentType { get; set; } = "";

        public string? GCashReferenceNumber { get; set; }

        public int? MembershipTypeId { get; set; }

        public MembershipType? MembershipType { get; set; }

        public long? MemberMembershipId { get; set; }

        public MemberMembership? MemberMembership { get; set; }

        public string MembershipTypeNameSnapshot { get; set; } = "";

        public decimal PriceSnapshot { get; set; }

        public DateTime PaymentDate { get; set; } = DateTime.Now;

        public string Status { get; set; } = "Paid";

        public string ProcessedByUserId { get; set; } = "";
    }
}

