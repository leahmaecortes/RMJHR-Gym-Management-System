using System.ComponentModel.DataAnnotations;

namespace RJHMR_Gym_Management_System.Models;

public static class MembershipPlanCategories
{
    public const string WalkIn = "WalkIn";
    public const string Subscription = "Subscription";

    public static readonly string[] All = [WalkIn, Subscription];

    public static string Display(string planCategory) => planCategory switch
    {
        WalkIn => "Walk-In",
        Subscription => "Subscription",
        _ => planCategory
    };
}

public static class MembershipDurationUnits
{
    public const string Day = "Day";
    public const string Week = "Week";
    public const string Month = "Month";
    public const string Year = "Year";

    public static readonly string[] All = [Day, Week, Month, Year];
}

public class MembershipType
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [Required, MaxLength(30)]
    public string PlanCategory { get; set; } = MembershipPlanCategories.Subscription;

    public decimal Price { get; set; }

    public int DurationValue { get; set; } = 1;

    [Required, MaxLength(20)]
    public string DurationUnit { get; set; } = MembershipDurationUnits.Month;

    public bool IsSubscription { get; set; } = true;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    [MaxLength(100)]
    public string? CreatedByUserId { get; set; }

    [MaxLength(100)]
    public string? UpdatedByUserId { get; set; }

    public byte[]? RowVersion { get; set; }

    public ICollection<MemberMembership> MemberMemberships { get; set; } = new List<MemberMembership>();
}

