using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

public class ContinueModel : PageModel
{
    public IActionResult OnGet()
    {
        if (!AppPermissions.IsAdmin(User))
        {
            return RedirectToPage("/Login");
        }

        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
        return Page();
    }
}
