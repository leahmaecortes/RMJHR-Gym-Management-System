using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

// Stores equipment category information
public class EquipmentCategory
{
    // Unique ID of the equipment category
    public int CategoryId { get; set; }

    // Name of the equipment category
    [Required, StringLength(100)]
    public string CategoryName { get; set; } = string.Empty;

    // Shows if the category is available for use
    public bool IsActive { get; set; } = true;

    // Marks if the category has been deleted
    public bool IsDeleted { get; set; }

    // Stores the equipment under this category
    public ICollection<Equipment> Equipment { get; set; } = new List<Equipment>();
}
