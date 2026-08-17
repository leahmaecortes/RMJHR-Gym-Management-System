using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class AttendanceModel : PageModel
{
    private readonly IAttendanceService _attendanceService;
    private readonly IAppDateTimeProvider _clock;

    public AttendanceModel(IAttendanceService attendanceService, IAppDateTimeProvider clock)
    {
        _attendanceService = attendanceService;
        _clock = clock;
    }

    [BindProperty(SupportsGet = true)]
    public DateTime AttendanceDate { get; set; }

    [BindProperty(SupportsGet = true)]
    public string AttendanceSearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string AttendanceType { get; set; } = string.Empty;

    public AttendanceReportResult AttendanceReport { get; private set; } = new(DateTime.MinValue, 0, 0, 0, Array.Empty<AttendanceReportRow>());
    public DateTime LocalToday => _clock.Today;
    public string ValidationMessage { get; private set; } = string.Empty;

    public void OnGet()
    {
        AttendanceSearchTerm = AttendanceSearchTerm?.Trim() ?? string.Empty;
        if (AttendanceDate == default) AttendanceDate = LocalToday;
        if (AttendanceDate.Date > LocalToday)
        {
            ValidationMessage = "Future dates are not available in the attendance report.";
            AttendanceReport = new AttendanceReportResult(AttendanceDate.Date, 0, 0, 0, Array.Empty<AttendanceReportRow>());
            return;
        }
        if (!string.IsNullOrWhiteSpace(AttendanceType) && AttendanceType is not ("Member" or "WalkIn"))
        {
            AttendanceType = string.Empty;
            ValidationMessage = "Invalid attendance type filter was ignored.";
        }

        AttendanceReport = _attendanceService.GetReport(AttendanceDate, AttendanceSearchTerm, AttendanceType);
    }
}
