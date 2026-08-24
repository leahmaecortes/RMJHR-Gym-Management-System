using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models
{
    // Represents system users and their access roles
    public class User
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = "";

        [Required]
        [StringLength(50)]
        public string Username { get; set; } = "";

        [Required]
        [StringLength(254)]
        public string Email { get; set; } = "";

        [Required]
        public string Password { get; set; } = "";

        // Determines user permissions in the system
        [Required]
        public string Role { get; set; } = "Admin";

        public bool IsActive { get; set; } = true;

        public string? ProfilePicture { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    // Stores administrator security PIN information
    public class AdministratorSecurityPin
    {
        public long Id { get; set; }

        // Links security PIN to administrator account
        public int AdministratorUserId { get; set; }

        public User? AdministratorUser { get; set; }

        // Stores encrypted administrator PIN
        [Required]
        [StringLength(500)]
        public string PinHash { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        // Tracks failed PIN attempts for security
        public int FailedAttemptCount { get; set; }

        public DateTime? LockedUntil { get; set; }

        public bool IsActive { get; set; } = true;
    }

    // Form model used when creating or updating administrator PIN
    public class AdministratorPinForm
    {
        [Required(ErrorMessage = "PIN is required.")]
        [StringLength(32, MinimumLength = 4, ErrorMessage = "PIN must be 4 to 32 characters.")]
        [RegularExpression(@"^\d+$", ErrorMessage = "PIN must contain digits only.")]
        public string NewPin { get; set; } = string.Empty;

        [Required(ErrorMessage = "Confirm the PIN.")]
        [Compare(nameof(NewPin), ErrorMessage = "PIN confirmation must match.")]
        [RegularExpression(@"^\d+$", ErrorMessage = "PIN must contain digits only.")]
        public string ConfirmPin { get; set; } = string.Empty;
    }
}
