using System.ComponentModel.DataAnnotations;

namespace RJHMR_Gym_Management_System.Models
{
    public class Equipment
    {
        [Key]
        public string Id { get; set; } = $"EQP-{Guid.NewGuid().ToString().Substring(0, 8).ToUpper()}";

        [Required(ErrorMessage = "Equipment Name is required")]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string Condition { get; set; } = "Good";

        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = "Active";
        public DateTime? PurchaseDate { get; set; }
        public string Location { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string Image { get; set; } = string.Empty;
    }
}
