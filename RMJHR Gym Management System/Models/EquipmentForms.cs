using System.ComponentModel.DataAnnotations;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace RMJHR_Gym_Management_System.Models
{
    // Stores the form data when creating new equipment
    public class EquipmentCreateForm
    {
        // Equipment name is required and has a maximum length
        [Required(ErrorMessage = "Equipment Name is required.")]
        [StringLength(120, ErrorMessage = "Equipment Name cannot exceed 120 characters.")]
        public string EquipmentName { get; set; } = string.Empty;

        // Optional equipment description
        [StringLength(200, ErrorMessage = "Description cannot exceed 200 characters.")]
        public string? Description { get; set; }

        // Selected equipment category
        [Range(1, int.MaxValue, ErrorMessage = "Please select an equipment category.")]
        public int CategoryId { get; set; }
    }

    // Stores the form data when editing existing equipment
    public class EquipmentEditForm
    {
        // ID of the equipment being edited
        [Required]
        public string EquipmentId { get; set; } = string.Empty;

        // Updated equipment name
        [Required(ErrorMessage = "Equipment Name is required.")]
        [StringLength(120, ErrorMessage = "Equipment Name cannot exceed 120 characters.")]
        public string EquipmentName { get; set; } = string.Empty;

        // Updated equipment description
        [StringLength(200, ErrorMessage = "Description cannot exceed 200 characters.")]
        public string? Description { get; set; }

        // Updated equipment category
        [Range(1, int.MaxValue, ErrorMessage = "Please select an equipment category.")]
        public int CategoryId { get; set; }

        // Updated total equipment quantity
        [Range(0, int.MaxValue, ErrorMessage = "Total Quantity cannot be negative.")]
        public int TotalQuantity { get; set; }
    }

    // Stores the form data for equipment status changes
    public class EquipmentStatusActionForm
    {
        // Equipment ID for the action
        [Required]
        public string EquipmentId { get; set; } = string.Empty;

        // Quantity affected by the action (repair, damage, broken, etc.)
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1.")]
        public int Quantity { get; set; }

        // Optional notes about the action
        [StringLength(500)]
        public string? Remarks { get; set; }
    }
}
