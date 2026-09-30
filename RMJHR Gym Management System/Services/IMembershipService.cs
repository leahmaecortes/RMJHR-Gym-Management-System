using System.ComponentModel.DataAnnotations;
using RMJHR_Gym_Management_System.Models;

namespace RMJHR_Gym_Management_System.Services;

public sealed record MembershipTypeSummary(
    int Id,
    string Name,
    string Description,
    string PlanCategory,
    decimal Price,
    int DurationValue,
    string DurationUnit,
    bool IsSubscription,
    bool IsActive,
    int ActiveMembers,
    bool CanDelete,
    byte[] RowVersion);

public sealed record MembershipMemberSummary(
    int Id,
    string MemberCode,
    string FullName,
    string MembershipType,
    string PlanCategory,
    DateTime StartDate,
    DateTime ExpirationDate,
    string Status,
    decimal Price,
    decimal AmountPaid,
    string PaymentStatus,
    bool IsArchived);

public sealed record MembershipPaymentSummary(string MemberName, string Date, string Method, decimal Amount, string Status);

public sealed record SalesReportRow(
    int PaymentId,
    string ReceiptNumber,
    DateTime TransactionDate,
    string PaymentType,
    string CustomerName,
    string MemberCode,
    string MembershipPlan,
    decimal Amount,
    decimal AmountPaid,
    decimal CashReceived,
    decimal ChangeAmount,
    string PaymentMethod,
    string GCashReferenceNumber,
    string PaymentStatus,
    string ProcessedBy);

public sealed record SalesReportResult(
    IReadOnlyList<SalesReportRow> Rows,
    decimal TotalSales,
    int CompletedTransactions,
    decimal RegistrationSales,
    decimal RenewalSales,
    decimal WalkInSales);

public sealed record SalesReportFilter(
    DateTime? DateFrom,
    DateTime? DateTo,
    string PaymentType,
    int? MembershipTypeId,
    string PaymentMethod,
    string Status,
    string SearchTerm);

public sealed record MembershipHistorySummary(
    string MembershipType,
    DateTime StartDate,
    DateTime ExpirationDate,
    string Status,
    decimal AmountPaid,
    string PaymentStatus);

public sealed record MembershipReceiptSummary(
    string GymName,
    string ReceiptNumber,
    string TransactionNumber,
    DateTime TransactionDate,
    string MemberCode,
    string MemberName,
    string ContactNumber,
    string PreviousMembershipType,
    string MembershipType,
    string MembershipDuration,
    DateTime StartDate,
    DateTime ExpirationDate,
    decimal MembershipPrice,
    decimal Tax,
    decimal Discount,
    decimal Subtotal,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal CashReceived,
    decimal Change,
    string PaymentStatus,
    string PaymentMethod,
    string GCashReferenceNumber,
    string CashierName,
    string ThankYouMessage);

public sealed record MemberDetailsSummary(
    int Id,
    string MemberCode,
    string FirstName,
    string LastName,
    string FullName,
    string Gender,
    DateTime BirthDate,
    string ContactNumber,
    string Address,
    string MembershipType,
    string PlanCategory,
    decimal MembershipPrice,
    DateTime StartDate,
    DateTime ExpirationDate,
    string MembershipStatus,
    decimal AmountPaid,
    string PaymentStatus,
    string PaymentMethod,
    string CurrentMembership,
    DateTime CreatedDate,
    string CreatedBy,
    bool IsActive,
    IReadOnlyList<MembershipHistorySummary> MembershipHistory);

public sealed record MembershipManagementData(
    IReadOnlyList<MembershipMemberSummary> Members,
    IReadOnlyList<MembershipTypeSummary> MembershipTypes,
    int TotalMembers,
    int ActiveMembers,
    int NearExpiryMembers,
    int ExpiredMembers,
    int WalkInMembers,
    int SubscriptionMembers,
    decimal TodayIncome,
    decimal MonthlySales,
    IReadOnlyList<MembershipPaymentSummary> RecentPayments,
    int[] WeeklyAttendance);

public sealed record MembershipTypeForm
{
    public int Id { get; init; }

    [Required, MaxLength(100)]
    public string Name { get; init; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; init; }

    [Required]
    public string PlanCategory { get; init; } = MembershipPlanCategories.Subscription;

    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Price must be greater than zero.")]
    public decimal Price { get; init; }

    [Range(1, 1000, ErrorMessage = "Duration must be greater than zero.")]
    public int DurationValue { get; init; } = 1;

    [Required]
    public string DurationUnit { get; init; } = MembershipDurationUnits.Month;

    public bool IsActive { get; init; } = true;

    public string? RowVersion { get; init; }
}

public sealed record WalkInRateForm
{
    public int Id { get; init; }

    [Range(typeof(decimal), "0.01", "999999999", ErrorMessage = "Price must be greater than zero.")]
    public decimal Price { get; init; }

    public bool IsActive { get; init; } = true;

    public string? RowVersion { get; init; }
}

public sealed record MemberEditForm
{
    public int Id { get; init; }

    [Required, MaxLength(100)]
    public string FirstName { get; init; } = string.Empty;

    [Required, MaxLength(100)]
    public string LastName { get; init; } = string.Empty;

    [MaxLength(30)]
    public string Gender { get; init; } = string.Empty;

    public DateTime? BirthDate { get; init; }

    [MaxLength(30)]
    public string ContactNumber { get; init; } = string.Empty;

    [MaxLength(250)]
    public string Address { get; init; } = string.Empty;
}

public sealed record MemberEnrollmentForm
{
    public int MemberId { get; init; }

    [Required, MaxLength(100)]
    public string FirstName { get; init; } = string.Empty;

    [Required, MaxLength(100)]
    public string LastName { get; init; } = string.Empty;

    [MaxLength(30)]
    public string Gender { get; init; } = string.Empty;

    public DateTime? BirthDate { get; init; }

    [MaxLength(30)]
    public string ContactNumber { get; init; } = string.Empty;

    [MaxLength(250)]
    public string Address { get; init; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Membership Type is required.")]
    public int MembershipTypeId { get; init; }

    public DateTime? StartDate { get; init; }

    [Range(0, 999999999)]
    public decimal AmountPaid { get; init; }

    public string PaymentStatus { get; init; } = "Paid";

    public string PaymentType { get; init; } = "Cash";

    public string? GCashReferenceNumber { get; init; }
}

public sealed record WalkInPaymentForm
{
    [Required, MaxLength(100)]
    public string CustomerName { get; init; } = string.Empty;

    [MaxLength(30)]
    public string? ContactNumber { get; init; }

    public DateTime? WalkInDate { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "Walk-In plan is required.")]
    public int MembershipTypeId { get; init; }

    [Range(0.01, 999999999)]
    public decimal AmountPaid { get; init; }

    public string PaymentType { get; init; } = "Cash";

    public string? GCashReferenceNumber { get; init; }
}

public sealed record MembershipOperationResult(bool Success, string Message, object? Payload = null, Dictionary<string, string[]>? Errors = null)
{
    public static MembershipOperationResult Ok(string message, object? payload = null) => new(true, message, payload);
    public static MembershipOperationResult Fail(string message, string key = "") => new(false, message, null, new Dictionary<string, string[]> { [key] = [message] });
    public static MembershipOperationResult Fail(Dictionary<string, string[]> errors) => new(false, string.Empty, null, errors);
}

public interface IMembershipService
{
    IReadOnlyList<MembershipTypeSummary> GetMembershipTypes(string? searchTerm = null, string? statusFilter = null, string? categoryFilter = null, string? sortBy = null);
    IReadOnlyList<MembershipTypeSummary> GetActiveMembershipTypes();
    IReadOnlyList<MembershipTypeSummary> GetActiveSubscriptionMembershipTypes();
    MembershipTypeSummary? GetMembershipType(int id);
    MembershipOperationResult AddMembershipType(MembershipTypeForm form, string? userName);
    MembershipOperationResult UpdateMembershipType(MembershipTypeForm form, string? userName);
    MembershipOperationResult UpdateWalkInRate(WalkInRateForm form, string? userName);
    MembershipOperationResult SetMembershipTypeActive(int id, bool isActive, string? rowVersion, string? userName);
    MembershipOperationResult DeleteMembershipType(int id);
    MembershipManagementData GetMembershipManagementData(string? memberSearch = null, int? membershipTypeId = null, string? statusFilter = null);
    MemberDetailsSummary? GetMemberDetails(int id);
    MembershipOperationResult EnrollMember(MemberEnrollmentForm form, string? userName);
    MembershipOperationResult ProcessWalkInPayment(WalkInPaymentForm form, string? userName);
    MembershipOperationResult UpdateMember(MemberEditForm form, string? userName);
    MembershipOperationResult ArchiveMember(int id, int? archivedByUserId);
    MembershipOperationResult RestoreMember(int id, int? restoredByUserId);
    MembershipOperationResult RenewMember(int memberId, int membershipTypeId, decimal amountPaid, string? paymentType, string? gCashReferenceNumber, string? userName);
    SalesReportResult GetSalesReport(SalesReportFilter filter);
    MembershipReceiptSummary? GetReceipt(int paymentId);
    DateTime CalculateExpiration(DateTime startDate, int durationValue, string durationUnit);
    DateTime CalculateRenewalStartDate(int memberId);
}




