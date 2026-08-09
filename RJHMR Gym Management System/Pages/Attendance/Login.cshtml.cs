using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages.Attendance;

public class LoginModel : PageModel
{
    private readonly IAttendanceQueueAuthService _authService;

    public LoginModel(IAttendanceQueueAuthService authService) => _authService = authService;

    [BindProperty, Required]
    public string Username { get; set; } = string.Empty;

    [BindProperty, Required]
    public string Password { get; set; } = string.Empty;

    public string ErrorMessage { get; private set; } = string.Empty;

    public IActionResult OnGet()
    {
        if (AttendanceQueueAuth.IsQueueUser(User)) return RedirectToPage("/Attendance/Queue");
        Response.GetTypedHeaders().CacheControl = new Microsoft.Net.Http.Headers.CacheControlHeaderValue
        {
            NoStore = true,
            NoCache = true,
            MaxAge = TimeSpan.Zero
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        var result = _authService.ValidateCredentials(Username, Password);
        if (!result.Success || result.User is null)
        {
            ErrorMessage = result.Message;
            return Page();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.User.Id.ToString()),
            new(ClaimTypes.Name, result.User.Username),
            new(ClaimTypes.GivenName, result.User.FullName),
            new(ClaimTypes.Role, result.User.Role),
            new(AttendanceQueueAuth.QueueModeClaim, AttendanceQueueAuth.QueueModeValue)
        };

        var identity = new ClaimsIdentity(claims, AttendanceQueueAuth.Scheme);
        var properties = new AuthenticationProperties
        {
            IsPersistent = false,
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        };

        await HttpContext.SignInAsync(AttendanceQueueAuth.Scheme, new ClaimsPrincipal(identity), properties);
        return RedirectToPage("/Attendance/Queue");
    }
}
