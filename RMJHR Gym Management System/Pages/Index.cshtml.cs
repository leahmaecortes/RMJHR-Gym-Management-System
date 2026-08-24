using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles initial page routing based on user authentication and role
public class IndexModel : PageModel
{
    // Redirects users to login or their assigned dashboard page
    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToPage("/Login");
        }

        // Redirects authenticated users to their role-specific page
        return RedirectToPage(AppPermissions.DefaultPageForRole(User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value));
    }
}
