using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles user logout and authentication session removal
public class LogoutModel : PageModel
{
    // Redirects users to login page
    public IActionResult OnGet() => RedirectToPage("/Login");

    // Clears authentication sessions and redirects to login
    public async Task<IActionResult> OnPostAsync()
    {
        // Removes active authentication sessions
        await HttpContext.SignOutAsync(AttendanceQueueAuth.Scheme);
        await HttpContext.SignOutAsync(AdminAuth.Scheme);
        // Prevents browser from caching protected pages
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return RedirectToPage("/Login");
    }
}
