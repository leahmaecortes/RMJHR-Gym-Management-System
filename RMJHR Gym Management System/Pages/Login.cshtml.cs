
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles user authentication and role-based login access
public class LoginModel : PageModel
{
    private readonly IAdminAuthService _authService;

    // Injects authentication service
    public LoginModel(IAdminAuthService authService) => _authService = authService;

    // Login credentials entered by user
    [BindProperty, Required]
    public string UsernameOrEmail { get; set; } = string.Empty;

    [BindProperty, Required]
    public string Password { get; set; } = string.Empty;

    public string ErrorMessage { get; private set; } = string.Empty;

    // Displays login page if user is not authenticated
    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToLandingPage();
        SetNoCache();
        return Page();
    }

    // Validates credentials and creates authentication session
    public async Task<IActionResult> OnPostAsync()
    {
        SetNoCache();
        if (!ModelState.IsValid) return Page();

        var result = _authService.ValidateAccountCredentials(UsernameOrEmail, Password);
        // Shows error when credentials are invalid
        if (!result.Success || result.User is null)
        {
            ErrorMessage = result.Message;
            return Page();
        }

        // Creates user claims for authentication and authorization
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.User.Id.ToString()),
            new(ClaimTypes.Name, result.User.Username),
            new(ClaimTypes.GivenName, result.User.FullName),
            new(ClaimTypes.Email, result.User.Email),
            new(ClaimTypes.Role, result.User.Role)
        };

        var identity = new ClaimsIdentity(claims, AdminAuth.Scheme);
        // Creates login session with expiration time
        await HttpContext.SignInAsync(AdminAuth.Scheme, new ClaimsPrincipal(identity), new AuthenticationProperties
        {
            IsPersistent = false,
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
        });

        return RedirectToLandingPage(result.User.Role);
    }

    // Redirects user to page based on assigned role
    private IActionResult RedirectToLandingPage(string? role = null)
    {
        var userRole = role ?? User.FindFirstValue(ClaimTypes.Role);
        return RedirectToPage(AppPermissions.DefaultPageForRole(userRole));
    }

    // Prevents browser from caching authentication pages
    private void SetNoCache()
    {
        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate, max-age=0";
        Response.Headers.Pragma = "no-cache";
        Response.Headers.Expires = "0";
    }
}
