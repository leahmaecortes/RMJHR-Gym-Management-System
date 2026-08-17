using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RMJHR_Gym_Management_System.Pages;

public class IndexModel : PageModel
{
    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return RedirectToPage("/Login");
        }

        return User.IsInRole("Admin")
            ? RedirectToPage("/Continue")
            : RedirectToPage("/Members");
    }
}
