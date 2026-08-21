using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RMJHR_Gym_Management_System.Data;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed class AttendanceService : IAttendanceService
{
    private const int DuplicateMemberMinutes = 5;
    private const int DuplicateWalkInMinutes = 2;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<AttendanceService> _logger;
    private readonly IAppDateTimeProvider _clock;

    public AttendanceService(ApplicationDbContext db, ILogger<AttendanceService> logger, IAppDateTimeProvider clock)
    {
        _db = db;
        _logger = logger;
        _clock = clock;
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
        var today = _clock.Today;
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

    public AttendanceQueueState GetQueueState()
    {
        var entries = _db.AttendanceQueueEntries
            .AsNoTracking()
            .Where(item => item.Status == AttendanceQueueStatuses.Waiting || item.Status == AttendanceQueueStatuses.Serving)
            .OrderBy(item => item.Status == AttendanceQueueStatuses.Serving ? 0 : 1)
            .ThenBy(item => item.QueuedAt)
            .ToList();

        return new AttendanceQueueState(
            entries.Where(item => item.Status == AttendanceQueueStatuses.Serving).Select(ToQueueSummary).FirstOrDefault(),
            entries.Where(item => item.Status == AttendanceQueueStatuses.Waiting).Select(ToQueueSummary).ToList());
    }

    public AttendanceOperationResult AddMemberToQueue(int memberId, string? createdBy)
    {
        if (memberId <= 0) return AttendanceOperationResult.Fail("Select a member before adding to the queue.", GetQueueState());

        var now = _clock.Now;
        try
        {
            var member = _db.Members
                .Include(item => item.CurrentMembership)
                    .ThenInclude(membership => membership!.MembershipType)
                .SingleOrDefault(item => item.Id == memberId);

            var validation = ValidateMemberForAttendance(member, now);
            if (!string.IsNullOrWhiteSpace(validation)) return AttendanceOperationResult.Fail(validation, GetQueueState());

            if (HasActiveMemberQueueEntry(member!.Id))
                return AttendanceOperationResult.Fail("This person is already in the queue.", GetQueueState());

            var recentCutoff = now.AddMinutes(-DuplicateMemberMinutes);
            if (_db.Attendance.Any(item => item.MemberId == member.Id && item.CheckInDateTime >= recentCutoff))
                return AttendanceOperationResult.Fail("Attendance was already recorded recently.", GetQueueState());

            _db.AttendanceQueueEntries.Add(new AttendanceQueueEntry
            {
                EntryType = AttendanceTypes.Member,
                MemberId = member.Id,
                DisplayName = $"{member.FirstName} {member.LastName}".Trim(),
                ReferenceCode = member.MemberCode,
                PlanName = member.CurrentMembership?.MembershipTypeNameSnapshot ?? member.MembershipType,
                Status = AttendanceQueueStatuses.Waiting,
                QueuedAt = now,
                CreatedBy = UserName(createdBy)
            });
            _db.SaveChanges();
            return AttendanceOperationResult.Ok("Member added to the attendance queue.", GetQueueState());
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Duplicate or invalid member queue entry for member {MemberId}.", memberId);
            return AttendanceOperationResult.Fail("This person is already in the queue.", GetQueueState());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add member {MemberId} to the attendance queue.", memberId);
            return AttendanceOperationResult.Fail("Unable to add this member to the queue. Please try again.", GetQueueState());
        }
    }

    public AttendanceOperationResult AddWalkInToQueue(int walkInTransactionId, string? createdBy)
    {
        if (walkInTransactionId <= 0) return AttendanceOperationResult.Fail("Select a valid Walk-In payment before adding to the queue.", GetQueueState());

        var now = _clock.Now;
        try
        {
            var transaction = _db.WalkInTransactions
                .Include(item => item.Payment)
                .SingleOrDefault(item => item.Id == walkInTransactionId);

            var validation = ValidateWalkInForAttendance(transaction, now);
            if (!string.IsNullOrWhiteSpace(validation)) return AttendanceOperationResult.Fail(validation, GetQueueState());

            if (HasActiveWalkInQueueEntry(transaction!.Id))
                return AttendanceOperationResult.Fail("This person is already in the queue.", GetQueueState());

            var recentCutoff = now.AddMinutes(-DuplicateWalkInMinutes);
            var upperName = transaction.CustomerName.ToUpperInvariant();
            if (_db.Attendance.Any(item =>
                item.AttendanceType == AttendanceTypes.WalkIn &&
                item.WalkInName != null &&
                item.WalkInName.ToUpper() == upperName &&
                item.CheckInDateTime >= recentCutoff))
            {
                return AttendanceOperationResult.Fail("Attendance was already recorded recently.", GetQueueState());
            }

            _db.AttendanceQueueEntries.Add(new AttendanceQueueEntry
            {
                EntryType = AttendanceTypes.WalkIn,
                WalkInTransactionId = transaction.Id,
                DisplayName = transaction.CustomerName,
                ReferenceCode = $"Payment #{transaction.PaymentId}",
                PlanName = transaction.WalkInPlanNameSnapshot,
                Status = AttendanceQueueStatuses.Waiting,
                QueuedAt = now,
                CreatedBy = UserName(createdBy)
            });
            _db.SaveChanges();
            return AttendanceOperationResult.Ok("Walk-In customer added to the attendance queue.", GetQueueState());
        }
        catch (DbUpdateException ex)
        {
            _logger.LogWarning(ex, "Duplicate or invalid walk-in queue entry for transaction {WalkInTransactionId}.", walkInTransactionId);
            return AttendanceOperationResult.Fail("This person is already in the queue.", GetQueueState());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add walk-in transaction {WalkInTransactionId} to the attendance queue.", walkInTransactionId);
            return AttendanceOperationResult.Fail("Unable to add this Walk-In customer to the queue. Please try again.", GetQueueState());
        }
    }

    public AttendanceOperationResult ServeNext(string? updatedBy)
    {
        using var transaction = _db.Database.BeginTransaction();
        try
        {
            if (_db.AttendanceQueueEntries.Any(item => item.Status == AttendanceQueueStatuses.Serving))
                return AttendanceOperationResult.Fail("A queue entry is already being served.", GetQueueState());

            var nextEntry = _db.AttendanceQueueEntries
                .Where(item => item.Status == AttendanceQueueStatuses.Waiting)
                .OrderBy(item => item.QueuedAt)
                .FirstOrDefault();

            if (nextEntry is null) return AttendanceOperationResult.Fail("There is no one waiting in the queue.", GetQueueState());

            nextEntry.Status = AttendanceQueueStatuses.Serving;
            nextEntry.ServedAt = _clock.Now;
            nextEntry.UpdatedBy = UserName(updatedBy);
            _db.SaveChanges();
            transaction.Commit();
            return AttendanceOperationResult.Ok("Now serving the next queue entry.", GetQueueState());
        }
        catch (DbUpdateException ex)
        {
            transaction.Rollback();
            _logger.LogWarning(ex, "Unable to serve next attendance queue entry.");
            return AttendanceOperationResult.Fail("Another queue entry is already being served.", GetQueueState());
        }
        catch (Exception ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to serve next attendance queue entry.");
            return AttendanceOperationResult.Fail("Unable to serve the next queue entry. Please try again.", GetQueueState());
        }
    }

    public AttendanceOperationResult ConfirmServing(string? recordedBy)
    {
        using var transaction = _db.Database.BeginTransaction();
        var now = _clock.Now;
        try
        {
            var entry = _db.AttendanceQueueEntries
                .Include(item => item.Member)
                    .ThenInclude(member => member!.CurrentMembership)
                .Include(item => item.WalkInTransaction)
                    .ThenInclude(walkIn => walkIn!.Payment)
                .SingleOrDefault(item => item.Status == AttendanceQueueStatuses.Serving);

            if (entry is null) return AttendanceOperationResult.Fail("There is no queue entry currently being served.", GetQueueState());
            if (entry.AttendanceId.HasValue) return AttendanceOperationResult.Fail("Attendance has already been recorded for this queue entry.", GetQueueState());

            Attendance attendance;
            string memberCode = string.Empty;

            if (entry.EntryType == AttendanceTypes.Member)
            {
                var validation = ValidateMemberForAttendance(entry.Member, now);
                if (!string.IsNullOrWhiteSpace(validation)) return AttendanceOperationResult.Fail(validation, GetQueueState());

                var recentCutoff = now.AddMinutes(-DuplicateMemberMinutes);
                if (_db.Attendance.Any(item => item.MemberId == entry.MemberId && item.CheckInDateTime >= recentCutoff))
                    return AttendanceOperationResult.Fail("Attendance was already recorded recently.", GetQueueState());

                attendance = new Attendance
                {
                    AttendanceType = AttendanceTypes.Member,
                    MemberId = entry.MemberId,
                    WalkInName = null,
                    CheckInDateTime = now,
                    Date = now.Date,
                    TimeIn = now.TimeOfDay,
                    RecordedByUserId = UserName(recordedBy),
                    CreatedAt = now
                };
                memberCode = entry.Member?.MemberCode ?? string.Empty;
            }
            else
            {
                var validation = ValidateWalkInForAttendance(entry.WalkInTransaction, now);
                if (!string.IsNullOrWhiteSpace(validation)) return AttendanceOperationResult.Fail(validation, GetQueueState());

                var recentCutoff = now.AddMinutes(-DuplicateWalkInMinutes);
                var upperName = entry.DisplayName.ToUpperInvariant();
                if (_db.Attendance.Any(item =>
                    item.AttendanceType == AttendanceTypes.WalkIn &&
                    item.WalkInName != null &&
                    item.WalkInName.ToUpper() == upperName &&
                    item.CheckInDateTime >= recentCutoff))
                {
                    return AttendanceOperationResult.Fail("Attendance was already recorded recently.", GetQueueState());
                }

                attendance = new Attendance
                {
                    AttendanceType = AttendanceTypes.WalkIn,
                    MemberId = null,
                    WalkInName = entry.DisplayName,
                    CheckInDateTime = now,
                    Date = now.Date,
                    TimeIn = now.TimeOfDay,
                    RecordedByUserId = UserName(recordedBy),
                    CreatedAt = now
                };
            }

            _db.Attendance.Add(attendance);
            _db.SaveChanges();

            entry.AttendanceId = attendance.Id;
            entry.Status = AttendanceQueueStatuses.Completed;
            entry.CompletedAt = now;
            entry.UpdatedBy = UserName(recordedBy);
            _db.SaveChanges();
            transaction.Commit();

            return AttendanceOperationResult.Ok(
                "Attendance recorded successfully.",
                ToConfirmation(attendance, entry.DisplayName, memberCode),
                GetQueueState());
        }
        catch (Exception ex)
        {
            transaction.Rollback();
            _logger.LogError(ex, "Failed to confirm attendance queue entry.");
            return AttendanceOperationResult.Fail("Unable to record attendance. Please try again.", GetQueueState());
        }
    }

    public AttendanceOperationResult CancelQueueEntry(int queueEntryId, string? updatedBy)
    {
        if (queueEntryId <= 0) return AttendanceOperationResult.Fail("Select a valid queue entry.", GetQueueState());

        try
        {
            var entry = _db.AttendanceQueueEntries.SingleOrDefault(item => item.Id == queueEntryId);
            if (entry is null || entry.Status is AttendanceQueueStatuses.Completed or AttendanceQueueStatuses.Cancelled)
                return AttendanceOperationResult.Fail("This queue entry is no longer active.", GetQueueState());

            entry.Status = AttendanceQueueStatuses.Cancelled;
            entry.CancelledAt = _clock.Now;
            entry.UpdatedBy = UserName(updatedBy);
            _db.SaveChanges();
            return AttendanceOperationResult.Ok("Queue entry cancelled.", GetQueueState());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel attendance queue entry {QueueEntryId}.", queueEntryId);
            return AttendanceOperationResult.Fail("Unable to cancel this queue entry. Please try again.", GetQueueState());
        }
    }

    public AttendanceOperationResult RecordWalkIn(string? walkInName, string? recordedBy)
    {
        var name = Clean(walkInName);
        if (string.IsNullOrWhiteSpace(name)) return AttendanceOperationResult.Fail("Walk-In name is required.");
        if (name.Length > 120) return AttendanceOperationResult.Fail("Please enter a valid name.");

        var now = _clock.Now;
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
                CreatedAt = now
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
        if (transaction.WalkInDate.Date != _clock.Today)
            return AttendanceOperationResult.Fail("This Walk-In payment is not valid for today's attendance.");

        return RecordWalkIn(transaction.CustomerName, recordedBy);
    }

    public AttendanceOperationResult RecordMember(int memberId, string? recordedBy)
    {
        if (memberId <= 0) return AttendanceOperationResult.Fail("Select a member before logging attendance.");

        var now = _clock.Now;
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
                CreatedAt = now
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

    public AttendanceReportResult GetReport(DateTime dateFrom, DateTime dateTo, string? searchTerm, string? attendanceType)
    {
        var range = new ReportDateRange(dateFrom, dateTo);
        var query = _db.Attendance
            .AsNoTracking()
            .Include(attendance => attendance.Member)
            .Where(attendance => attendance.CheckInDateTime >= range.Start && attendance.CheckInDateTime < range.ExclusiveEnd);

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
            range.DateFrom,
            range.DateTo,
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
            DisplayStaffName(attendance.RecordedByUserId));
    }

    private static AttendanceConfirmation ToConfirmation(Attendance attendance, string name, string memberCode) => new(
        name,
        AttendanceTypes.Display(attendance.AttendanceType),
        memberCode,
        attendance.CheckInDateTime,
        DisplayStaffName(attendance.RecordedByUserId));

    private static AttendanceQueueEntrySummary ToQueueSummary(AttendanceQueueEntry entry) => new(
        entry.Id,
        AttendanceTypes.Display(entry.EntryType),
        entry.DisplayName,
        entry.ReferenceCode,
        entry.PlanName,
        entry.Status,
        entry.QueuedAt,
        entry.ServedAt);

    private static string ValidateMemberForAttendance(Member? member, DateTime now)
    {
        if (member is null || member.CurrentMembership?.Status == MembershipStatuses.Cancelled)
            return "The selected member could not be found.";
        if (!member.IsActive) return "This membership is inactive.";
        if (member.CurrentMembership is null) return "This member is not currently eligible to check in.";
        if (member.CurrentMembership.StartDate.Date > now.Date || member.CurrentMembership.ExpirationDate.Date < now.Date)
            return "This membership has expired.";
        if (member.CurrentMembership.Status is MembershipStatuses.Expired or MembershipStatuses.WalkInCompleted or MembershipStatuses.Cancelled)
            return "This member is not currently eligible to check in.";

        return string.Empty;
    }

    private static string ValidateWalkInForAttendance(WalkInTransaction? transaction, DateTime now)
    {
        if (transaction is null || transaction.Payment is null || transaction.Payment.Status != "Paid")
            return "The selected Walk-In payment could not be validated.";
        if (transaction.WalkInDate.Date != now.Date)
            return "This Walk-In payment is not valid for today's attendance.";

        return string.Empty;
    }

    private bool HasActiveMemberQueueEntry(int memberId) => _db.AttendanceQueueEntries.Any(item =>
        item.MemberId == memberId &&
        (item.Status == AttendanceQueueStatuses.Waiting || item.Status == AttendanceQueueStatuses.Serving));

    private bool HasActiveWalkInQueueEntry(int walkInTransactionId) => _db.AttendanceQueueEntries.Any(item =>
        item.WalkInTransactionId == walkInTransactionId &&
        (item.Status == AttendanceQueueStatuses.Waiting || item.Status == AttendanceQueueStatuses.Serving));

    private static string Clean(string? value) => value?.Trim() ?? string.Empty;

    private static string DisplayStaffName(string? userName) => StaffDisplayName.ForAuditValue(userName);

    private static string UserName(string? userName) => StaffDisplayName.ForAuditValue(userName);
}
