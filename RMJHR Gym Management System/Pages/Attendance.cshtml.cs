using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles admin access and redirects to the attendance queue
public class AttendanceModel : PageModel
{
    // Authenticates administrator before accessing attendance queue
    public async Task<IActionResult> OnGetAsync()
    {
        var adminAuth = await HttpContext.AuthenticateAsync(AdminAuth.Scheme);
        // Redirects unauthorized users to login page
        if (!adminAuth.Succeeded || !AppPermissions.IsAdmin(adminAuth.Principal))
        {
            return RedirectToPage("/Login");
        }

        // Updates claims to enable attendance queue access mode
        var adminClaims = adminAuth.Principal.Claims.ToList();
        adminClaims.RemoveAll(claim => claim.Type == AttendanceQueueAuth.QueueModeClaim);
        adminClaims.Add(new Claim(AttendanceQueueAuth.QueueModeClaim, AttendanceQueueAuth.QueueModeValue));

        // Creates temporary authentication session for attendance queue
        await HttpContext.SignInAsync(
            AttendanceQueueAuth.Scheme,
            new ClaimsPrincipal(new ClaimsIdentity(adminClaims, AttendanceQueueAuth.Scheme)),
            new AuthenticationProperties
            {
                IsPersistent = false,
                IssuedUtc = DateTimeOffset.UtcNow,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
            });

        // Prevents browser from caching attendance queue pages
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return RedirectToPage("/Attendance/Queue");
    }
}
