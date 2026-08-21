using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

public class IndexModel : PageModel
{
    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToPage("/Login");
        }

        return RedirectToPage(AppPermissions.DefaultPageForRole(User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value));
    }
}
