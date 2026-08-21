using System.Security.Claims;

namespace RMJHR_Gym_Management_System.Services;

public sealed record HeaderNotificationSummary(int ActiveCount, IReadOnlyList<HeaderNotificationItem> Items);

public sealed record HeaderNotificationItem(
    string Title,
    string Message,
    string Detail,
    string Icon,
    string Url,
    DateTime SortDate);

public interface INotificationSummaryService
{
    HeaderNotificationSummary GetHeaderNotifications(ClaimsPrincipal? user, int maxItems = 12);
}
