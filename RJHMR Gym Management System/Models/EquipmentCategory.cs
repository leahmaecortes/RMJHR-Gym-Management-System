using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

public class EquipmentCategory
{
    public int CategoryId { get; set; }

    [Required, StringLength(100)]
    public string CategoryName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ICollection<Equipment> Equipment { get; set; } = new List<Equipment>();
}
