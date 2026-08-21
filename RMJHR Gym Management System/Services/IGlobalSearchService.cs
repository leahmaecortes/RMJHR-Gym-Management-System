namespace RMJHR_Gym_Management_System.Services;

public sealed record GlobalSearchResult(
    string Type,
    string Id,
    string Title,
    string Subtitle,
    string Url);

public sealed record GlobalSearchResponse(
    string Query,
    IReadOnlyList<GlobalSearchResult> Results);

public interface IGlobalSearchService
{
    GlobalSearchResponse Search(
        string? term,
        bool canSearchMemberships,
        bool canSearchPayments,
        bool canSearchEquipment,
        bool canSearchUsers);
}
