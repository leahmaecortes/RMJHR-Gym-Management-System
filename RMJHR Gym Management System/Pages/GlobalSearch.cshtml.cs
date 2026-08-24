using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

// Handles global search requests based on user permissions
[Authorize]
public class GlobalSearchModel : PageModel
{
    private readonly IGlobalSearchService _globalSearchService;

    public GlobalSearchModel(IGlobalSearchService globalSearchService) => _globalSearchService = globalSearchService;

    // Searches available records according to user access
    public IActionResult OnGet(string? term)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();

        // Applies permission-based filtering to search results
        var response = _globalSearchService.Search(
            term,
            AppPermissions.CanAccessMemberships(User),
            AppPermissions.CanAccessPayments(User),
            AppPermissions.CanAccessEquipment(User),
            AppPermissions.CanManageUsers(User));
        // Returns search results for frontend display
        return new JsonResult(new
        {
            query = response.Query,
            results = response.Results.Select(item => new
            {
                type = item.Type,
                id = item.Id,
                title = item.Title,
                subtitle = item.Subtitle,
                url = item.Url
            })
        });
    }
}
