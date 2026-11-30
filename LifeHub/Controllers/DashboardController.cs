using System.Security.Claims;
using LifeHub.Extensions;
using LifeHub.BusinessLogicLayer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly DashboardService _dashboardService;
        public DashboardController(DashboardService dashboardService) => _dashboardService = dashboardService;

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userName = User.FindFirstValue(ClaimTypes.Name) ?? "bạn";
            var model = await _dashboardService.GetOverviewAsync(User.GetUserId(), userName);
            return View(model);
        }
    }
}
