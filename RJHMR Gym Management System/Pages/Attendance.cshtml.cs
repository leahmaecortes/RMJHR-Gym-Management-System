using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages;

public class AttendanceModel : PageModel
{
    public async Task<IActionResult> OnGetAsync()
    {
        var adminAuth = await HttpContext.AuthenticateAsync(AdminAuth.Scheme);
        if (!adminAuth.Succeeded || adminAuth.Principal?.IsInRole("Admin") != true)
        {
            return RedirectToPage("/Login");
        }

        var adminClaims = adminAuth.Principal.Claims.ToList();
        adminClaims.RemoveAll(claim => claim.Type == AttendanceQueueAuth.QueueModeClaim);
        adminClaims.Add(new Claim(AttendanceQueueAuth.QueueModeClaim, AttendanceQueueAuth.QueueModeValue));

        await HttpContext.SignInAsync(
            AttendanceQueueAuth.Scheme,
            new ClaimsPrincipal(new ClaimsIdentity(adminClaims, AttendanceQueueAuth.Scheme)),
            new AuthenticationProperties
            {
                IsPersistent = false,
                IssuedUtc = DateTimeOffset.UtcNow,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            });

        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return RedirectToPage("/Attendance/Queue");
    }
}
