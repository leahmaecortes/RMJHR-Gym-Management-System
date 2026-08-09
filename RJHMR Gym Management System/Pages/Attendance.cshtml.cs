using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RJHMR_Gym_Management_System.Pages;

public class AttendanceModel : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Attendance/Login");
}
