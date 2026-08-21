using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class NotificationSummaryService : INotificationSummaryService
{
    private const int NearExpiryDays = 7;
    private readonly ApplicationDbContext _db;
    private readonly IAppDateTimeProvider _clock;

    public NotificationSummaryService(ApplicationDbContext db, IAppDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public HeaderNotificationSummary GetHeaderNotifications(ClaimsPrincipal? user, int maxItems = 12)
    {
        var today = _clock.Today;
        var nearExpiryLimit = today.AddDays(NearExpiryDays);
        var notifications = new List<HeaderNotificationItem>();

        if (AppPermissions.CanAccessMemberships(user))
        {
            var currentMemberships = _db.MemberMemberships
                .AsNoTracking()
                .Include(item => item.Member)
                .Include(item => item.MembershipType)
                .Where(item => item.IsActive && item.Status != MembershipStatuses.Cancelled && item.Member != null)
                .ToList();

            notifications.AddRange(currentMemberships
                .Where(item => item.ExpirationDate.Date < today)
                .Select(item => new HeaderNotificationItem(
                    "Membership Expired",
                    $"{MemberName(item)} - expired {item.ExpirationDate:MMM d, yyyy}",
                    item.MembershipTypeNameSnapshot,
                    "bi-person-x",
                    "/Members?StatusFilter=Expired",
                    item.ExpirationDate)));

            notifications.AddRange(currentMemberships
                .Where(item => item.ExpirationDate.Date >= today && item.ExpirationDate.Date <= nearExpiryLimit)
                .Select(item => new HeaderNotificationItem(
                    "Membership Expiring Soon",
                    $"{MemberName(item)} - expires {item.ExpirationDate:MMM d, yyyy}",
                    item.MembershipTypeNameSnapshot,
                    "bi-hourglass-split",
                    "/Members?StatusFilter=Near%20Expiry",
                    item.ExpirationDate)));
        }

        if (AppPermissions.CanAccessEquipment(user))
        {
            var equipment = _db.Equipment.AsNoTracking().Where(item =>
                    item.DamagedQuantity > 0 ||
                    item.BrokenQuantity > 0 ||
                    item.UnderRepairQuantity > 0)
                .ToList();

            notifications.AddRange(equipment
                .Where(item => item.BrokenQuantity > 0)
                .Select(item => new HeaderNotificationItem(
                    "Broken Equipment",
                    $"{item.EquipmentName} - {Pluralize(item.BrokenQuantity, "unit")} broken",
                    item.EquipmentId,
                    "bi-exclamation-octagon",
                    $"/EquipmentDetails?EquipmentId={Uri.EscapeDataString(item.EquipmentId)}",
                    _clock.Today)));

            notifications.AddRange(equipment
                .Where(item => item.DamagedQuantity > 0)
                .Select(item => new HeaderNotificationItem(
                    "Damaged Equipment",
                    $"{item.EquipmentName} - {Pluralize(item.DamagedQuantity, "unit")} damaged",
                    item.EquipmentId,
                    "bi-shield-x",
                    $"/EquipmentDetails?EquipmentId={Uri.EscapeDataString(item.EquipmentId)}",
                    _clock.Today)));

            notifications.AddRange(equipment
                .Where(item => item.UnderRepairQuantity > 0)
                .Select(item => new HeaderNotificationItem(
                    "Equipment Under Repair",
                    $"{item.EquipmentName} - {Pluralize(item.UnderRepairQuantity, "unit")} under repair",
                    item.EquipmentId,
                    "bi-wrench-adjustable",
                    $"/EquipmentDetails?EquipmentId={Uri.EscapeDataString(item.EquipmentId)}",
                    _clock.Today)));

            notifications.AddRange(_db.InventoryItems
                .AsNoTracking()
                .Include(item => item.Equipment)
                .Where(item => !item.IsDeleted && item.Quantity > 0 && item.Quantity < item.MinimumStockLevel)
                .ToList()
                .Select(item => new HeaderNotificationItem(
                    "Low Stock",
                    $"{item.ItemName} - current quantity: {item.Quantity}",
                    $"Minimum stock: {item.MinimumStockLevel}",
                    "bi-archive",
                    "/InventoryManagement",
                    _clock.Today)));
        }

        var ordered = notifications
            .OrderBy(item => SeverityRank(item.Title))
            .ThenBy(item => item.SortDate)
            .ThenBy(item => item.Message)
            .ToList();

        return new HeaderNotificationSummary(ordered.Count, ordered.Take(maxItems).ToList());
    }

    private static string MemberName(MemberMembership membership)
    {
        var member = membership.Member;
        return member is null ? "Member" : $"{member.FirstName} {member.LastName}".Trim();
    }

    private static string Pluralize(int quantity, string noun) => quantity == 1 ? $"1 {noun}" : $"{quantity} {noun}s";

    private static int SeverityRank(string title) => title switch
    {
        "Membership Expired" => 0,
        "Broken Equipment" => 1,
        "Membership Expiring Soon" => 2,
        "Damaged Equipment" => 3,
        "Low Stock" => 4,
        "Equipment Under Repair" => 5,
        _ => 10
    };
}
