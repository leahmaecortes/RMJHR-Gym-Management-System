using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages;

public class AttendanceModel : PageModel
{
    private readonly IAttendanceService _attendanceService;

    public AttendanceModel(IAttendanceService attendanceService) => _attendanceService = attendanceService;

    public IReadOnlyList<AttendanceReportRow> RecentCheckIns { get; private set; } = Array.Empty<AttendanceReportRow>();

    public void OnGet() => LoadPage();

    public JsonResult OnGetSearchMembers(string term) => new(new
    {
        success = true,
        members = _attendanceService.SearchMembers(term).Select(member => new
        {
            id = member.Id,
            memberCode = member.MemberCode,
            fullName = member.FullName,
            membershipType = member.MembershipType,
            membershipStatus = member.MembershipStatus,
            planCategory = member.PlanCategory,
            expirationDate = member.ExpirationDate.ToString("MMM d, yyyy")
        })
    });

    public IActionResult OnPostWalkIn(string walkInName)
    {
        var result = _attendanceService.RecordWalkIn(walkInName, User.Identity?.Name);
        return ResultResponse(result);
    }

    public IActionResult OnPostMember(int memberId)
    {
        var result = _attendanceService.RecordMember(memberId, User.Identity?.Name);
        return ResultResponse(result);
    }

    private IActionResult ResultResponse(AttendanceOperationResult result)
    {
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (!isAjax)
        {
            LoadPage();
            return Page();
        }

        return new JsonResult(new
        {
            success = result.Success,
            message = result.Message,
            confirmation = result.Confirmation is null ? null : new
            {
                name = result.Confirmation.Name,
                attendanceType = result.Confirmation.AttendanceType,
                memberCode = result.Confirmation.MemberCode,
                checkInDate = result.Confirmation.CheckInDateTime.ToString("MMMM d, yyyy"),
                checkInTime = result.Confirmation.CheckInDateTime.ToString("h:mm tt"),
                recordedBy = result.Confirmation.RecordedBy
            },
            recent = _attendanceService.GetRecentCheckIns().Select(ToRecent)
        });
    }

    private void LoadPage() => RecentCheckIns = _attendanceService.GetRecentCheckIns();

    private static object ToRecent(AttendanceReportRow row) => new
    {
        name = row.Name,
        attendanceType = row.AttendanceType,
        checkInTime = row.CheckInDateTime.ToString("h:mm tt")
    };
}
