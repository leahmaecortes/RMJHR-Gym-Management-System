using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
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

    public AttendanceQueueState Queue { get; private set; } = new(null, Array.Empty<AttendanceQueueEntrySummary>());

    public IActionResult OnGet()
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return RedirectToPage("/Attendance/Login");
        SetNoCache();
        Queue = _attendanceService.GetQueueState();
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

    public IActionResult OnGetQueueState()
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return new JsonResult(new
        {
            success = true,
            queue = QueueResponse(_attendanceService.GetQueueState())
        });
    }

    public IActionResult OnPostAddMember(int memberId)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.AddMemberToQueue(memberId, OperatorName));
    }

    public IActionResult OnPostAddWalkIn(int walkInTransactionId)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.AddWalkInToQueue(walkInTransactionId, OperatorName));
    }

    public IActionResult OnPostServeNext()
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.ServeNext(OperatorName));
    }

    public IActionResult OnPostConfirmServing()
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.ConfirmServing(OperatorName));
    }

    public IActionResult OnPostCancel(int queueEntryId)
    {
        if (!AttendanceQueueAuth.IsQueueUser(User)) return Unauthorized();
        return ResultResponse(_attendanceService.CancelQueueEntry(queueEntryId, OperatorName));
    }

    public async Task<IActionResult> OnPostExitAsync()
    {
        await HttpContext.SignOutAsync(AttendanceQueueAuth.Scheme);
        await HttpContext.SignOutAsync(AdminAuth.Scheme);
        SetNoCache();
        return RedirectToPage("/Login");
    }

    private IActionResult ResultResponse(AttendanceOperationResult result)
    {
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";
        if (!isAjax) return Page();

        return new JsonResult(new
        {
            success = result.Success,
            message = result.Message,
            queue = QueueResponse(result.Queue ?? _attendanceService.GetQueueState()),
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

    private static object QueueResponse(AttendanceQueueState queue) => new
    {
        nowServing = queue.NowServing is null ? null : QueueEntryResponse(queue.NowServing),
        waiting = queue.Waiting.Select(QueueEntryResponse)
    };

    private static object QueueEntryResponse(AttendanceQueueEntrySummary entry) => new
    {
        id = entry.Id,
        entryType = entry.EntryType,
        displayName = entry.DisplayName,
        referenceCode = entry.ReferenceCode,
        planName = entry.PlanName,
        status = entry.Status,
        queuedAt = entry.QueuedAt.ToString("h:mm tt"),
        servedAt = entry.ServedAt?.ToString("h:mm tt")
    };

    private void SetNoCache()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
    }
}
