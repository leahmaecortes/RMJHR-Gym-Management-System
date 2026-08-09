using RJHMR_Gym_Management_System.Models;

namespace RJHMR_Gym_Management_System.Services;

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
    DateTime SelectedDate,
    int TotalAttendance,
    int MemberTotal,
    int WalkInTotal,
    IReadOnlyList<AttendanceReportRow> Rows);

public sealed record AttendanceOperationResult(bool Success, string Message, AttendanceConfirmation? Confirmation = null)
{
    public static AttendanceOperationResult Ok(string message, AttendanceConfirmation confirmation) => new(true, message, confirmation);
    public static AttendanceOperationResult Fail(string message) => new(false, message);
}

public interface IAttendanceService
{
    IReadOnlyList<AttendanceMemberSearchResult> SearchMembers(string? searchTerm, int take = 8);
    IReadOnlyList<AttendanceWalkInSearchResult> SearchWalkIns(string? searchTerm, int take = 8);
    IReadOnlyList<AttendanceReportRow> GetRecentCheckIns(int take = 10);
    AttendanceOperationResult RecordWalkIn(string? walkInName, string? recordedBy);
    AttendanceOperationResult RecordWalkInTransaction(int walkInTransactionId, string? recordedBy);
    AttendanceOperationResult RecordMember(int memberId, string? recordedBy);
    AttendanceReportResult GetReport(DateTime selectedDate, string? searchTerm, string? attendanceType);
}
