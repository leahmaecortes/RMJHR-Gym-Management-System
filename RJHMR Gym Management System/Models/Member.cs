using System.ComponentModel.DataAnnotations;

namespace RJHMR_Gym_Management_System.Models
{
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

        public DateTime StartDate { get; set; }

        public DateTime ExpirationDate { get; set; }

        public bool IsActive { get; set; }

        public string? Photo { get; set; }
    }
}
