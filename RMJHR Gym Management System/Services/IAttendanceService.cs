using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed record AttendanceMemberSearchResult(
    int Id,
    string MemberCode,
    string FullName,
    string MembershipType,
    string MembershipStatus,
    string PlanCategory,
    DateTime ExpirationDate);

public sealed record AttendanceWalkInSearchResult(
    int Id,
    int PaymentId,
    string CustomerName,
    string ContactNumber,
    string WalkInPlan,
    DateTime WalkInDate,
    decimal AmountPaid);

public sealed record AttendanceConfirmation(
    string Name,
    string AttendanceType,
    string MemberCode,
    DateTime CheckInDateTime,
    string RecordedBy);

public sealed record AttendanceReportRow(
    string Name,
    string AttendanceType,
    string MemberCode,
    string MembershipType,
    DateTime CheckInDateTime,
    string RecordedBy);

public sealed record AttendanceReportResult(
    DateTime DateFrom,
    DateTime DateTo,
    int TotalAttendance,
    int MemberTotal,
    int WalkInTotal,
    IReadOnlyList<AttendanceReportRow> Rows);

public sealed record AttendanceQueueEntrySummary(
    int Id,
    string EntryType,
    string DisplayName,
    string ReferenceCode,
    string PlanName,
    string Status,
    DateTime QueuedAt,
    DateTime? ServedAt);

public sealed record AttendanceQueueState(
    AttendanceQueueEntrySummary? NowServing,
    IReadOnlyList<AttendanceQueueEntrySummary> Waiting);

public sealed record AttendanceOperationResult(
    bool Success,
    string Message,
    AttendanceConfirmation? Confirmation = null,
    AttendanceQueueState? Queue = null)
{
    public static AttendanceOperationResult Ok(string message, AttendanceConfirmation confirmation) => new(true, message, confirmation);
    public static AttendanceOperationResult Ok(string message, AttendanceQueueState queue) => new(true, message, null, queue);
    public static AttendanceOperationResult Ok(string message, AttendanceConfirmation confirmation, AttendanceQueueState queue) => new(true, message, confirmation, queue);
    public static AttendanceOperationResult Fail(string message) => new(false, message);
    public static AttendanceOperationResult Fail(string message, AttendanceQueueState queue) => new(false, message, null, queue);
}

public interface IAttendanceService
{
    IReadOnlyList<AttendanceMemberSearchResult> SearchMembers(string? searchTerm, int take = 8);
    IReadOnlyList<AttendanceWalkInSearchResult> SearchWalkIns(string? searchTerm, int take = 8);
    AttendanceQueueState GetQueueState();
    AttendanceOperationResult AddMemberToQueue(int memberId, string? createdBy);
    AttendanceOperationResult AddWalkInToQueue(int walkInTransactionId, string? createdBy);
    AttendanceOperationResult ServeNext(string? updatedBy);
    AttendanceOperationResult ConfirmServing(string? recordedBy);
    AttendanceOperationResult CancelQueueEntry(int queueEntryId, string? updatedBy);
    IReadOnlyList<AttendanceReportRow> GetRecentCheckIns(int take = 10);
    AttendanceOperationResult RecordWalkIn(string? walkInName, string? recordedBy);
    AttendanceOperationResult RecordWalkInTransaction(int walkInTransactionId, string? recordedBy);
    AttendanceOperationResult RecordMember(int memberId, string? recordedBy);
    AttendanceReportResult GetReport(DateTime dateFrom, DateTime dateTo, string? searchTerm, string? attendanceType);
}
