using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles continuation page access for administrators
public class ContinueModel : PageModel
{

    // Checks admin permission before allowing page access
    public IActionResult OnGet()
    {
        if (!AppPermissions.IsAdmin(User))
        {
            return RedirectToPage("/Login");
        }

        // Prevents browser from caching protected pages
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return Page();
    }
}
