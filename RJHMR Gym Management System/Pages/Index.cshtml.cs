using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;

namespace RJHMR_Gym_Management_System.Pages
{
    public class DashboardModel : PageModel
    {
        private readonly IEquipmentService _equipmentService;
        private readonly IMembershipService _membershipService;

        public DashboardModel(IEquipmentService equipmentService, IMembershipService membershipService)
        {
            _equipmentService = equipmentService;
            _membershipService = membershipService;
        }

        public int TotalMembers { get; set; }
        public int ActiveMembers { get; set; }
        public int ExpiredMembers { get; set; }
        public int NearExpiryMembers { get; set; }
        public int TodayAttendance { get; set; }
        public decimal TodayIncome { get; set; }
        public decimal MonthlySales { get; set; }
        public int TotalEquipment { get; set; }
        public int LowStockAlertCount { get; set; }
        public int BrokenEquipmentCount { get; set; }
        public List<MembershipPaymentSummary> RecentPayments { get; set; } = new();
        public List<AlertItem> SystemAlerts { get; set; } = new();
        public int[] WeeklyAttendance { get; set; } = new int[7];

        public void OnGet()
        {
            var dashboard = _membershipService.GetDashboard();
            TotalMembers = dashboard.TotalMembers;
            ActiveMembers = dashboard.ActiveMembers;
            ExpiredMembers = dashboard.ExpiredMembers;
            NearExpiryMembers = dashboard.NearExpiryMembers;
            TodayAttendance = dashboard.WeeklyAttendance.LastOrDefault();
            TodayIncome = dashboard.TodayIncome;
            MonthlySales = dashboard.MonthlySales;
            RecentPayments = dashboard.RecentPayments.ToList();
            WeeklyAttendance = dashboard.WeeklyAttendance;

            var equipment = _equipmentService.GetDashboard();
            TotalEquipment = equipment.TotalEquipment;
            LowStockAlertCount = equipment.Items.Count(item => item.TotalQuantity > 0 && item.AvailableQuantity == 0);
            BrokenEquipmentCount = equipment.BrokenQuantity;

            SystemAlerts = new List<AlertItem>
            {
                new() { Type = "Warning", Message = "Review memberships nearing expiration." },
                new() { Type = "Info", Message = "Pending payments should be verified by staff." }
            };

            if (BrokenEquipmentCount > 0)
            {
                SystemAlerts.Insert(0, new AlertItem
                {
                    Type = "Danger",
                    Message = $"{BrokenEquipmentCount} equipment unit{(BrokenEquipmentCount == 1 ? " is" : "s are")} marked as broken."
                });
            }
        }
    }

    public class AlertItem
    {
        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
    }
}
