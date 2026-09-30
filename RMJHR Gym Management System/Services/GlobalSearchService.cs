using Microsoft.EntityFrameworkCore;
using RMJHR_Gym_Management_System.Data;

namespace RMJHR_Gym_Management_System.Services;

public sealed class GlobalSearchService : IGlobalSearchService
{
    private const int ResultsPerCategory = 5;
    private const string ReceiptPrefix = "RCP-";
    private const string TransactionPrefix = "TXN-";
    private readonly ApplicationDbContext _db;

    public GlobalSearchService(ApplicationDbContext db) => _db = db;

    public GlobalSearchResponse Search(
        string? term,
        bool canSearchMemberships,
        bool canSearchPayments,
        bool canSearchEquipment,
        bool canSearchUsers)
    {
        var query = term?.Trim() ?? string.Empty;
        if (query.Length < 2) return new GlobalSearchResponse(query, Array.Empty<GlobalSearchResult>());

        var results = new List<GlobalSearchResult>();
        if (canSearchMemberships) results.AddRange(SearchMembers(query));
        if (canSearchPayments) results.AddRange(SearchPayments(query));
        if (canSearchEquipment) results.AddRange(SearchEquipment(query));
        if (canSearchUsers) results.AddRange(SearchUsers(query));

        return new GlobalSearchResponse(query, results);
    }

    private IReadOnlyList<GlobalSearchResult> SearchMembers(string query)
    {
        var pattern = ContainsPattern(query);
        return _db.Members
            .AsNoTracking()
            .Include(member => member.CurrentMembershipType)
            .Where(member => !member.IsArchived)
            .Where(member =>
                EF.Functions.Like(member.MemberCode, pattern) ||
                EF.Functions.Like(member.FirstName, pattern) ||
                EF.Functions.Like(member.LastName, pattern) ||
                EF.Functions.Like(member.FirstName + " " + member.LastName, pattern) ||
                EF.Functions.Like(member.ContactNumber, pattern) ||
                EF.Functions.Like(member.MembershipType, pattern) ||
                (member.CurrentMembershipType != null && EF.Functions.Like(member.CurrentMembershipType.Name, pattern)))
            .OrderBy(member => member.MemberCode == query ? 0 : 1)
            .ThenBy(member => member.LastName)
            .ThenBy(member => member.FirstName)
            .Take(ResultsPerCategory)
            .Select(member => new GlobalSearchResult(
                "Members",
                member.MemberCode,
                (member.FirstName + " " + member.LastName).Trim(),
                member.MemberCode + " | " + (member.CurrentMembershipType != null ? member.CurrentMembershipType.Name : member.MembershipType),
                "/Members?memberId=" + member.Id))
            .ToList();
    }

    private IReadOnlyList<GlobalSearchResult> SearchPayments(string query)
    {
        var paymentId = ExactPaymentIdFromSearch(query);
        var paymentRange = PaymentIdPrefixRangeFromSearch(query);
        var pattern = ContainsPattern(query);
        var normalizedNumber = NormalizePaymentNumberSearch(query);
        var broadReceiptSearch = normalizedNumber is "RCP" or "RCP-" or "TXN" or "TXN-";

        var payments = _db.Payments
            .AsNoTracking()
            .Include(payment => payment.Member)
            .Where(payment =>
                (paymentId.HasValue && payment.Id == paymentId.Value) ||
                (paymentRange.HasValue && payment.Id >= paymentRange.Value.Start && payment.Id <= paymentRange.Value.End) ||
                broadReceiptSearch ||
                (payment.Member != null &&
                    (EF.Functions.Like(payment.Member.MemberCode, pattern) ||
                     EF.Functions.Like(payment.Member.FirstName, pattern) ||
                     EF.Functions.Like(payment.Member.LastName, pattern) ||
                     EF.Functions.Like(payment.Member.FirstName + " " + payment.Member.LastName, pattern))) ||
                (payment.CustomerName != null && EF.Functions.Like(payment.CustomerName, pattern)) ||
                (payment.GCashReferenceNumber != null && EF.Functions.Like(payment.GCashReferenceNumber, pattern)))
            .OrderBy(payment => paymentId.HasValue && payment.Id == paymentId.Value ? 0 : 1)
            .ThenBy(payment => paymentRange.HasValue && payment.Id >= paymentRange.Value.Start && payment.Id <= paymentRange.Value.End ? 0 : 1)
            .ThenByDescending(payment => payment.PaymentDate)
            .Take(ResultsPerCategory)
            .Select(payment => new
            {
                payment.Id,
                payment.Amount,
                Customer = payment.Member == null
                    ? payment.CustomerName ?? "Walk-In Customer"
                    : (payment.Member.FirstName + " " + payment.Member.LastName).Trim()
            })
            .ToList();

        return payments
            .Select(payment => new GlobalSearchResult(
                "Payments",
                ReceiptNumber(payment.Id),
                ReceiptNumber(payment.Id),
                $"{payment.Customer} | PHP {payment.Amount:N2}",
                "/Reports/Sales?paymentId=" + payment.Id))
            .ToList();
    }

    private IReadOnlyList<GlobalSearchResult> SearchEquipment(string query)
    {
        var pattern = ContainsPattern(query);
        var equipmentItems = _db.Equipment
            .AsNoTracking()
            .Include(equipment => equipment.Category)
            .Where(equipment =>
                EF.Functions.Like(equipment.EquipmentId, pattern) ||
                EF.Functions.Like(equipment.EquipmentName, pattern) ||
                (equipment.Description != null && EF.Functions.Like(equipment.Description, pattern)) ||
                EF.Functions.Like(equipment.Category.CategoryName, pattern))
            .OrderBy(equipment => equipment.EquipmentId == query ? 0 : 1)
            .ThenBy(equipment => equipment.EquipmentName)
            .Take(ResultsPerCategory)
            .ToList();

        return equipmentItems
            .Select(equipment => new GlobalSearchResult(
                "Equipment",
                equipment.EquipmentId,
                equipment.EquipmentName,
                equipment.EquipmentId + " | " + equipment.Category.CategoryName,
                "/EquipmentDetails?equipmentId=" + Uri.EscapeDataString(equipment.EquipmentId)))
            .ToList();
    }

    private IReadOnlyList<GlobalSearchResult> SearchUsers(string query)
    {
        var pattern = ContainsPattern(query);
        var users = _db.Users
            .AsNoTracking()
            .Where(user =>
                EF.Functions.Like(user.FullName, pattern) ||
                EF.Functions.Like(user.Username, pattern) ||
                EF.Functions.Like(user.Email, pattern))
            .OrderBy(user => user.Username == query ? 0 : 1)
            .ThenBy(user => user.FullName)
            .Take(ResultsPerCategory)
            .ToList();

        return users
            .Select(user => new GlobalSearchResult(
                "Users",
                user.Username,
                user.FullName,
                user.Username + " | " + user.Email,
                "/UserManagement?SearchTerm=" + Uri.EscapeDataString(user.Username) + "&userId=" + user.Id))
            .ToList();
    }

    private static int? ExactPaymentIdFromSearch(string query)
    {
        var normalized = NormalizePaymentNumberSearch(query);
        if (normalized.StartsWith(ReceiptPrefix, StringComparison.OrdinalIgnoreCase) ||
            normalized.StartsWith(TransactionPrefix, StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[4..];
        }

        if (normalized.Length is 0 or > 6 || normalized.Any(character => !char.IsDigit(character))) return null;
        return int.TryParse(normalized, out var id) ? id : null;
    }

    private static (int Start, int End)? PaymentIdPrefixRangeFromSearch(string query)
    {
        var normalized = NormalizePaymentNumberSearch(query);
        if (!normalized.StartsWith(ReceiptPrefix, StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith(TransactionPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var digits = normalized[4..];
        if (digits.Length is 0 or > 6 || digits.Any(character => !char.IsDigit(character))) return null;

        var multiplier = (int)Math.Pow(10, 6 - digits.Length);
        var start = int.Parse(digits) * multiplier;
        return (start, start + multiplier - 1);
    }

    private static string ReceiptNumber(int paymentId) => $"{ReceiptPrefix}{paymentId:D6}";

    private static string NormalizePaymentNumberSearch(string query) => query.Trim().ToUpperInvariant();

    private static string ContainsPattern(string query) => $"%{EscapeLikePattern(query.Trim())}%";

    private static string EscapeLikePattern(string value) =>
        value.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]");
}
