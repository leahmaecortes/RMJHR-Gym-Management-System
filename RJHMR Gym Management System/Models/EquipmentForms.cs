using System.ComponentModel.DataAnnotations;

namespace RJHMR_Gym_Management_System.Models
{
    public class EquipmentCreateForm
    {
        [Required(ErrorMessage = "Equipment Name is required.")]
        [StringLength(120, ErrorMessage = "Equipment Name cannot exceed 120 characters.")]
        public string EquipmentName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(200, ErrorMessage = "Description cannot exceed 200 characters.")]
        public string Description { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Please select an equipment category.")]
        public int CategoryId { get; set; }
    }

    public class EquipmentEditForm
    {
        [Required]
        public string EquipmentId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Equipment Name is required.")]
        [StringLength(120, ErrorMessage = "Equipment Name cannot exceed 120 characters.")]
        public string EquipmentName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required.")]
        [StringLength(200, ErrorMessage = "Description cannot exceed 200 characters.")]
        public string Description { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Please select an equipment category.")]
        public int CategoryId { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "Total Quantity cannot be negative.")]
        public int TotalQuantity { get; set; }
    }

    public class EquipmentStatusActionForm
    {
        [Required]
        public string EquipmentId { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1.")]
        public int Quantity { get; set; }

        [StringLength(500)]
        public string? Remarks { get; set; }
    }
}
