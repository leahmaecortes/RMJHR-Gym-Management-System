using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RMJHR_Gym_Management_System.Services;

namespace RMJHR_Gym_Management_System.Pages;

[Authorize]
public class GlobalSearchModel : PageModel
{
    private readonly IGlobalSearchService _globalSearchService;

    public GlobalSearchModel(IGlobalSearchService globalSearchService) => _globalSearchService = globalSearchService;

    public IActionResult OnGet(string? term)
    {
        if (User.Identity?.IsAuthenticated != true) return Unauthorized();

        var response = _globalSearchService.Search(
            term,
            AppPermissions.CanAccessMemberships(User),
            AppPermissions.CanAccessPayments(User),
            AppPermissions.CanAccessEquipment(User),
            AppPermissions.CanManageUsers(User));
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
