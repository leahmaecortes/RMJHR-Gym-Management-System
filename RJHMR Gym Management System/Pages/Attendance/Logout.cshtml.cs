using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Attendance;

public class LogoutModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Attendance/Login");

    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(AttendanceQueueAuth.Scheme);
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";

        var adminAuth = await HttpContext.AuthenticateAsync(AdminAuth.Scheme);
        if (adminAuth.Succeeded && adminAuth.Principal?.IsInRole("Admin") == true)
        {
            return RedirectToPage("/Members");
        }

        return RedirectToPage("/Login");
    }
}
