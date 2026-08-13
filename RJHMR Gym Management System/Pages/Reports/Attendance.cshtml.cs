using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages.Reports;

public class AttendanceModel : PageModel
{
    private readonly IAttendanceService _attendanceService;

    public AttendanceModel(IAttendanceService attendanceService) => _attendanceService = attendanceService;

    [BindProperty(SupportsGet = true)]
    public DateTime AttendanceDate { get; set; } = DateTime.Today;

    [BindProperty(SupportsGet = true)]
    public string AttendanceSearchTerm { get; set; } = string.Empty;

    [BindProperty(SupportsGet = true)]
    public string AttendanceType { get; set; } = string.Empty;

    public AttendanceReportResult AttendanceReport { get; private set; } = new(DateTime.Today, 0, 0, 0, Array.Empty<AttendanceReportRow>());

    public void OnGet()
    {
        AttendanceReport = _attendanceService.GetReport(AttendanceDate, AttendanceSearchTerm, AttendanceType);
    }
}
