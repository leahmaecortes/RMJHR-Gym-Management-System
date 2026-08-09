using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Attendance;

[Authorize(AuthenticationSchemes = AttendanceQueueAuth.Scheme)]
public class QueueModel : PageModel
{
    private readonly IAttendanceService _attendanceService;

    public QueueModel(IAttendanceService attendanceService) => _attendanceService = attendanceService;

    public string OperatorName => User.FindFirst(System.Security.Claims.ClaimTypes.GivenName)?.Value ?? User.Identity?.Name ?? "Operator";

    public IActionResult OnGet()
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return RedirectToPage("/Attendance/Login");
        SetNoCache();
        return Page();
    }

    public IActionResult OnGetSearchMembers(string term)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return new JsonResult(new
        {
            success = true,
            members = _attendanceService.SearchMembers(term).Select(member => new
            {
                id = member.Id,
                memberCode = member.MemberCode,
                fullName = member.FullName,
                membershipType = member.MembershipType,
                membershipStatus = member.MembershipStatus,
                expirationDate = member.ExpirationDate.ToString("MMM d, yyyy")
            })
        });
    }

    public IActionResult OnGetSearchWalkIns(string term)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return new JsonResult(new
        {
            success = true,
            walkIns = _attendanceService.SearchWalkIns(term).Select(item => new
            {
                id = item.Id,
                paymentId = item.PaymentId,
                customerName = item.CustomerName,
                contactNumber = item.ContactNumber,
                walkInPlan = item.WalkInPlan,
                walkInDate = item.WalkInDate.ToString("MMM d, yyyy"),
                amountPaid = item.AmountPaid
            })
        });
    }

    public IActionResult OnPostMember(int memberId)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.RecordMember(memberId, User.Identity?.Name));
    }

    public IActionResult OnPostWalkIn(int walkInTransactionId)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.RecordWalkInTransaction(walkInTransactionId, User.Identity?.Name));
    }

    private IActionResult ResultResponse(AttendanceOperationResult result)
    {
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (!isAjax) return Page();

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
            }
        });
    }

    private void SetNoCache()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
    }
}
