namespace RJHMR_Gym_Management_System.Services;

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
    HeaderNotificationSummary GetHeaderNotifications(int maxItems = 12);
}
