using System.Security.Claims;
using LifeHub.Extensions;
using LifeHub.BusinessLogicLayer;
using LifeHub.BusinessLogicLayer.SystemManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly DashboardService _dashboardService;
        private readonly SmartReminderService _smartReminders;

        public DashboardController(DashboardService dashboardService, SmartReminderService smartReminders)
        {
            _dashboardService = dashboardService;
            _smartReminders = smartReminders;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = User.GetUserId();
            await _smartReminders.SyncForUserAsync(userId);
            var userName = User.FindFirstValue(ClaimTypes.Name) ?? "bạn";
            var model = await _dashboardService.GetOverviewAsync(userId, userName);
            return View(model);
        }
    }
}
