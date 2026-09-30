using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models
{
    // Represents a gym member and their current membership information
    public class Member
    {
        public int Id { get; set; }

        [Required]
        public string MemberCode { get; set; } = "";

        [Required]
        public string FirstName { get; set; } = "";

        [Required]
        public string LastName { get; set; } = "";

        public string Gender { get; set; } = "";

        public DateTime BirthDate { get; set; }

        public string ContactNumber { get; set; } = "";

        public string Address { get; set; } = "";

        public string MembershipType { get; set; } = "";

        // Links member to the selected membership type
        public int? MembershipTypeId { get; set; }

        public MembershipType? CurrentMembershipType { get; set; }

        // Stores the active membership record of the member
        public long? CurrentMembershipId { get; set; }

        public MemberMembership? CurrentMembership { get; set; }

        public DateTime StartDate { get; set; }

        public DateTime ExpirationDate { get; set; }

        public bool IsActive { get; set; }

        public bool IsArchived { get; set; }

        public DateTime? ArchivedAt { get; set; }

        public int? ArchivedByUserId { get; set; }

        public DateTime? RestoredAt { get; set; }

        public int? RestoredByUserId { get; set; }

        public string? Photo { get; set; }

        // Stores all previous and current membership records
        public ICollection<MemberMembership> MembershipHistory { get; set; } = new List<MemberMembership>();
    }
}

