using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace RMJHR_Gym_Management_System.Pages
{
    // Handles the privacy page display
    public class PrivacyModel : PageModel
    {
        private readonly ILogger<PrivacyModel> _logger;

        // Injects logger for page monitoring
        public PrivacyModel(ILogger<PrivacyModel> logger)
        {
            _logger = logger;
        }

        // Loads the privacy page
        public void OnGet()
        {
        }
    }

}
