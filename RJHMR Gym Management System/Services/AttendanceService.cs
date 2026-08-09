using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RJHMR_Gym_Management_System.Data;
using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

public sealed class AttendanceService : IAttendanceService
{
    private const int DuplicateMemberMinutes = 5;
    private const int DuplicateWalkInMinutes = 2;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<AttendanceService> _logger;

    public AttendanceService(ApplicationDbContext db, ILogger<AttendanceService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public IReadOnlyList<AttendanceMemberSearchResult> SearchMembers(string? searchTerm, int take = 8)
    {
        var normalized = Clean(searchTerm);
        if (normalized.Length < 2) return Array.Empty<AttendanceMemberSearchResult>();

        var upper = normalized.ToUpperInvariant();
        return _db.Members
            .AsNoTracking()
            .Include(member => member.CurrentMembership)
                .ThenInclude(membership => membership!.MembershipType)
            .Where(member => member.CurrentMembership != null && member.CurrentMembership.Status != MembershipStatuses.Cancelled)
            .Where(member =>
                member.MemberCode.ToUpper().Contains(upper) ||
                member.FirstName.ToUpper().Contains(upper) ||
                member.LastName.ToUpper().Contains(upper) ||
                (member.FirstName + " " + member.LastName).ToUpper().Contains(upper))
            .OrderBy(member => member.LastName)
            .ThenBy(member => member.FirstName)
            .Take(Math.Clamp(take, 1, 20))
            .Select(member => new AttendanceMemberSearchResult(
                member.Id,
                member.MemberCode,
                (member.FirstName + " " + member.LastName).Trim(),
                member.MembershipType,
                member.CurrentMembership == null ? string.Empty : member.CurrentMembership.Status,
                member.CurrentMembership == null || member.CurrentMembership.MembershipType == null ? string.Empty : member.CurrentMembership.MembershipType.PlanCategory,
                member.CurrentMembership == null ? member.ExpirationDate : member.CurrentMembership.ExpirationDate))
            .ToList();
    }

    public IReadOnlyList<AttendanceReportRow> GetRecentCheckIns(int take = 10) => _db.Attendance
        .AsNoTracking()
        .Include(attendance => attendance.Member)
        .OrderByDescending(attendance => attendance.CheckInDateTime)
        .Take(Math.Clamp(take, 1, 20))
        .ToList()
        .Select(ToReportRow)
        .ToList();

    public IReadOnlyList<AttendanceWalkInSearchResult> SearchWalkIns(string? searchTerm, int take = 8)
    {
        var normalized = Clean(searchTerm);
        if (normalized.Length < 2) return Array.Empty<AttendanceWalkInSearchResult>();

        var upper = normalized.ToUpperInvariant();
        var today = DateTime.Today;
        return _db.WalkInTransactions
            .AsNoTracking()
            .Include(item => item.Payment)
            .Where(item => item.Payment != null && item.Payment.Status == "Paid")
            .Where(item => item.WalkInDate.Date == today)
            .Where(item =>
                item.CustomerName.ToUpper().Contains(upper) ||
                (item.ContactNumber ?? string.Empty).ToUpper().Contains(upper) ||
                item.PaymentId.ToString().Contains(normalized))
            .OrderByDescending(item => item.CreatedAt)
            .Take(Math.Clamp(take, 1, 20))
            .Select(item => new AttendanceWalkInSearchResult(
                item.Id,
                item.PaymentId,
                item.CustomerName,
                item.ContactNumber ?? string.Empty,
                item.WalkInPlanNameSnapshot,
                item.WalkInDate,
                item.AmountPaid))
            .ToList();
    }

    public AttendanceOperationResult RecordWalkIn(string? walkInName, string? recordedBy)
    {
        var name = Clean(walkInName);
        if (string.IsNullOrWhiteSpace(name)) return AttendanceOperationResult.Fail("Walk-In name is required.");
        if (name.Length > 120) return AttendanceOperationResult.Fail("Please enter a valid name.");

        var now = DateTime.Now;
        try
        {
            var recentCutoff = now.AddMinutes(-DuplicateWalkInMinutes);
            if (_db.Attendance.Any(item =>
                item.AttendanceType == AttendanceTypes.WalkIn &&
                item.WalkInName != null &&
                item.WalkInName.ToUpper() == name.ToUpper() &&
                item.CheckInDateTime >= recentCutoff))
            {
                return AttendanceOperationResult.Fail("Attendance was already recorded recently.");
            }

            var attendance = new Attendance
            {
                AttendanceType = AttendanceTypes.WalkIn,
                WalkInName = name,
                MemberId = null,
                CheckInDateTime = now,
                Date = now.Date,
                TimeIn = now.TimeOfDay,
                RecordedByUserId = UserName(recordedBy),
                CreatedAt = DateTime.UtcNow
            };
            _db.Attendance.Add(attendance);
            _db.SaveChanges();
            return AttendanceOperationResult.Ok("Attendance recorded successfully.", ToConfirmation(attendance, name, string.Empty));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record walk-in attendance for {WalkInName}.", name);
            return AttendanceOperationResult.Fail("Unable to record attendance. Please try again.");
        }
    }

    public AttendanceOperationResult RecordWalkInTransaction(int walkInTransactionId, string? recordedBy)
    {
        if (walkInTransactionId <= 0) return AttendanceOperationResult.Fail("Select a valid Walk-In payment before logging attendance.");

        var transaction = _db.WalkInTransactions
            .AsNoTracking()
            .Include(item => item.Payment)
            .SingleOrDefault(item => item.Id == walkInTransactionId);

        if (transaction is null || transaction.Payment is null || transaction.Payment.Status != "Paid")
            return AttendanceOperationResult.Fail("The selected Walk-In payment could not be validated.");
        if (transaction.WalkInDate.Date != DateTime.Today)
            return AttendanceOperationResult.Fail("This Walk-In payment is not valid for today's attendance.");

        return RecordWalkIn(transaction.CustomerName, recordedBy);
    }

    public AttendanceOperationResult RecordMember(int memberId, string? recordedBy)
    {
        if (memberId <= 0) return AttendanceOperationResult.Fail("Select a member before logging attendance.");

        var now = DateTime.Now;
        try
        {
            var member = _db.Members
                .Include(item => item.CurrentMembership)
                    .ThenInclude(membership => membership!.MembershipType)
                .SingleOrDefault(item => item.Id == memberId);
            if (member is null || member.CurrentMembership?.Status == MembershipStatuses.Cancelled)
                return AttendanceOperationResult.Fail("The selected member could not be found.");
            if (!member.IsActive) return AttendanceOperationResult.Fail("This membership is inactive.");
            if (member.CurrentMembership is null) return AttendanceOperationResult.Fail("This member is not currently eligible to check in.");
            if (member.CurrentMembership.StartDate.Date > now.Date || member.CurrentMembership.ExpirationDate.Date < now.Date)
                return AttendanceOperationResult.Fail("This membership has expired.");
            if (member.CurrentMembership.Status is MembershipStatuses.Expired or MembershipStatuses.WalkInCompleted or MembershipStatuses.Cancelled)
                return AttendanceOperationResult.Fail("This member is not currently eligible to check in.");

            var recentCutoff = now.AddMinutes(-DuplicateMemberMinutes);
            if (_db.Attendance.Any(item => item.MemberId == member.Id && item.CheckInDateTime >= recentCutoff))
                return AttendanceOperationResult.Fail("Attendance was already recorded recently.");

            var attendance = new Attendance
            {
                AttendanceType = AttendanceTypes.Member,
                MemberId = member.Id,
                WalkInName = null,
                CheckInDateTime = now,
                Date = now.Date,
                TimeIn = now.TimeOfDay,
                RecordedByUserId = UserName(recordedBy),
                CreatedAt = DateTime.UtcNow
            };
            _db.Attendance.Add(attendance);
            _db.SaveChanges();
            return AttendanceOperationResult.Ok("Attendance recorded successfully.", ToConfirmation(attendance, $"{member.FirstName} {member.LastName}".Trim(), member.MemberCode));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record member attendance for member {MemberId}.", memberId);
            return AttendanceOperationResult.Fail("Unable to record attendance. Please try again.");
        }
    }

    public AttendanceReportResult GetReport(DateTime selectedDate, string? searchTerm, string? attendanceType)
    {
        var day = selectedDate.Date;
        var nextDay = day.AddDays(1);
        var query = _db.Attendance
            .AsNoTracking()
            .Include(attendance => attendance.Member)
            .Where(attendance => attendance.CheckInDateTime >= day && attendance.CheckInDateTime < nextDay);

        if (attendanceType == AttendanceTypes.Member || attendanceType == AttendanceTypes.WalkIn)
            query = query.Where(attendance => attendance.AttendanceType == attendanceType);

        var normalized = Clean(searchTerm);
        if (!string.IsNullOrWhiteSpace(normalized))
        {
            var upper = normalized.ToUpperInvariant();
            query = query.Where(attendance =>
                (attendance.WalkInName ?? string.Empty).ToUpper().Contains(upper) ||
                (attendance.Member != null && (
                    attendance.Member.MemberCode.ToUpper().Contains(upper) ||
                    attendance.Member.FirstName.ToUpper().Contains(upper) ||
                    attendance.Member.LastName.ToUpper().Contains(upper))));
        }

        var rows = query
            .OrderBy(attendance => attendance.CheckInDateTime)
            .ToList()
            .Select(ToReportRow)
            .ToList();

        return new AttendanceReportResult(
            day,
            rows.Count,
            rows.Count(row => row.AttendanceType == AttendanceTypes.Display(AttendanceTypes.Member)),
            rows.Count(row => row.AttendanceType == AttendanceTypes.Display(AttendanceTypes.WalkIn)),
            rows);
    }

    private static AttendanceReportRow ToReportRow(Attendance attendance)
    {
        var isWalkIn = attendance.AttendanceType == AttendanceTypes.WalkIn;
        return new AttendanceReportRow(
            isWalkIn ? attendance.WalkInName ?? string.Empty : $"{attendance.Member?.FirstName} {attendance.Member?.LastName}".Trim(),
            AttendanceTypes.Display(attendance.AttendanceType),
            isWalkIn ? "-" : attendance.Member?.MemberCode ?? "-",
            isWalkIn ? "Walk-In" : attendance.Member?.MembershipType ?? "-",
            attendance.CheckInDateTime,
            attendance.RecordedByUserId ?? "System");
    }

    private static AttendanceConfirmation ToConfirmation(Attendance attendance, string name, string memberCode) => new(
        name,
        AttendanceTypes.Display(attendance.AttendanceType),
        memberCode,
        attendance.CheckInDateTime,
        attendance.RecordedByUserId ?? "System");

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string UserName(string? userName) => string.IsNullOrWhiteSpace(userName) ? "System" : userName.Trim();
}
