using System.ComponentModel.DataAnnotations;

namespace RMJHR_Gym_Management_System.Models;

// Defines available membership plans and categories
public static class MembershipPlanCategories
{
    public const string WalkIn = "WalkIn";
    public const string Subscription = "Subscription";

    public static readonly string[] All = [WalkIn, Subscription];

    // Converts category value into display format
    public static string Display(string planCategory) => planCategory switch
    {
        WalkIn => "Walk-In",
        Subscription => "Subscription",
        _ => planCategory
    };
}

// Defines valid membership duration units
public static class MembershipDurationUnits
{
    public const string Day = "Day";
    public const string Week = "Week";
    public const string Month = "Month";
    public const string Year = "Year";

    public static readonly string[] All = [Day, Week, Month, Year];
}

// Stores membership plan information offered by the gym
public class MembershipType
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    // Determines whether the plan is walk-in or subscription
    [Required, MaxLength(30)]
    public string PlanCategory { get; set; } = MembershipPlanCategories.Subscription;

    public decimal Price { get; set; }

    public int DurationValue { get; set; } = 1;

    // Defines the duration unit of the membership plan
    [Required, MaxLength(20)]
    public string DurationUnit { get; set; } = MembershipDurationUnits.Month;

    public bool IsSubscription { get; set; } = true;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    [MaxLength(100)]
    public string? CreatedByUserId { get; set; }

    [MaxLength(100)]
    public string? UpdatedByUserId { get; set; }

    public byte[]? RowVersion { get; set; }

    // Stores members who use this membership plan
    public ICollection<MemberMembership> MemberMemberships { get; set; } = new List<MemberMembership>();
}

