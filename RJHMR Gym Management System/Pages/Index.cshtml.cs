using Microsoft.AspNetCore.Mvc.RazorPages;
using RJHMR_Gym_Management_System.Services;
using System.Collections.Generic;

namespace RJHMR_Gym_Management_System.Pages
{
    public class DashboardModel : PageModel
    {
        private readonly IEquipmentService _equipmentService;

        public DashboardModel(IEquipmentService equipmentService) => _equipmentService = equipmentService;

        // KPI Metrics
        public int TotalMembers { get; set; } = 6;
        public int ActiveMembers { get; set; } = 2;
        public int ExpiredMembers { get; set; } = 2;
        public int TodayAttendance { get; set; } = 2;
        public decimal TodayIncome { get; set; } = 0.00m;
        public decimal MonthlySales { get; set; } = 1600.00m;
        public int TotalEquipment { get; set; } = 0;
        public int LowStockAlertCount { get; set; } = 0;
        public int BrokenEquipmentCount { get; set; } = 0;

        // Data Lists
        public List<PaymentItem> RecentPayments { get; set; } = new();
        public List<AlertItem> SystemAlerts { get; set; } = new();

        // Chart Data (Passed as JSON to frontend)
        public int[] WeeklyAttendance { get; set; } = { 0, 0, 0, 1, 2, 3, 2 }; // Thu, Fri, Sat, Sun, Mon, Tue, Wed

        public void OnGet()
        {
            var equipment = _equipmentService.GetDashboard();
            TotalEquipment = equipment.TotalEquipment;
            LowStockAlertCount = equipment.Items.Count(item => item.TotalQuantity > 0 && item.AvailableQuantity == 0);
            BrokenEquipmentCount = equipment.BrokenQuantity;

            RecentPayments = new List<PaymentItem>
            {
                new() { MemberName = "Rinner Quillopas", Date = "Jun 14, 2026", Method = "Cash", Amount = 1500.00m, Status = "Verified" },
                new() { MemberName = "Kate Mariane Dela Cerna", Date = "May 31, 2026", Method = "GCash", Amount = 1500.00m, Status = "Verified" },
                new() { MemberName = "Romnick Reyes", Date = "Jun 30, 2026", Method = "Cash", Amount = 500.00m, Status = "Verified" },
                new() { MemberName = "Kailee Flores", Date = "Jul 6, 2026", Method = "GCash", Amount = 1500.00m, Status = "Pending" },
                new() { MemberName = "Rhea Maturan", Date = "Jul 6, 2026", Method = "Cash", Amount = 100.00m, Status = "Verified" }
            };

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

    public class PaymentItem
    {
        public string MemberName { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Status { get; set; } = string.Empty; // Verified, Pending
    }

    public class AlertItem
    {
        public string Type { get; set; } = string.Empty; // Warning, Info, Danger
        public string Message { get; set; } = string.Empty;
    }
}
