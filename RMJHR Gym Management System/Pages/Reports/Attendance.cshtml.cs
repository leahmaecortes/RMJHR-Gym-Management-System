using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

// Handles attendance report display and filtering logic
public class AttendanceModel : PageModel
{
    private readonly IAttendanceService _attendanceService;
    private readonly IAppDateTimeProvider _clock;

    // Injects attendance service and date provider dependencies
    public AttendanceModel(IAttendanceService attendanceService, IAppDateTimeProvider clock)
    {
        _attendanceService = attendanceService;
        _clock = clock;
    }

    // Filter values received from the report page
    [BindProperty(SupportsGet = true)]
    public DateTime? DateFrom { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? DateTo { get; set; }

    [BindProperty(SupportsGet = true)]
    public string AttendanceSearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string AttendanceType { get; set; } = string.Empty;

    // Contains filtered attendance data for display
    public AttendanceReportResult AttendanceReport { get; private set; } = new(DateTime.MinValue, DateTime.MinValue, 0, 0, 0, Array.Empty<AttendanceReportRow>());
    public DateTime LocalToday => _clock.Today;
    public string ValidationMessage { get; private set; } = string.Empty;

    // Loads attendance report based on selected filters
    public void OnGet()
    {
        ApplyDefaultDateRange();
        AttendanceSearchTerm = AttendanceSearchTerm?.Trim() ?? string.Empty;
        // Prevents invalid date range selection
        if (DateFrom.HasValue && DateTo.HasValue && DateFrom.Value.Date > DateTo.Value.Date)
        {
            ValidationMessage = "Date From cannot be later than Date To.";
            AttendanceReport = new AttendanceReportResult(DateFrom.Value.Date, DateTo.Value.Date, 0, 0, 0, Array.Empty<AttendanceReportRow>());
            return;
        }
        // Allows only supported attendance type filters
        if (!string.IsNullOrWhiteSpace(AttendanceType) && AttendanceType is not ("Member" or "WalkIn"))
        {
            AttendanceType = string.Empty;
            ValidationMessage = "Invalid attendance type filter was ignored.";
        }

        AttendanceReport = _attendanceService.GetReport(DateFrom!.Value, DateTo!.Value, AttendanceSearchTerm, AttendanceType);
    }

    // Sets the default report range to the current month
    private void ApplyDefaultDateRange()
    {
        var currentMonth = ReportDateRangeDefaults.CurrentMonth(_clock.Today);
        DateFrom ??= currentMonth.DateFrom;
        DateTo ??= currentMonth.DateTo;
    }
}
