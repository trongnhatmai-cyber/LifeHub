using LifeHub.BusinessLogicLayer.FinanceManagement;
using LifeHub.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace LifeHub.Controllers
{
    [Authorize]
    public class FinanceController : Controller
    {
        private readonly FinanceDashboardService _financeDashboardService;

        public FinanceController(FinanceDashboardService financeDashboardService)
        {
            _financeDashboardService = financeDashboardService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var model = await _financeDashboardService.GetOverviewAsync(
                User.GetUserId(), DateOnly.FromDateTime(DateTime.Today));
            ViewBag.Wallets = model.WalletOptions;
            ViewBag.Categories = model.Categories;
            ViewBag.SavingsGoals = model.SavingsGoalOptions;
            return View(model);
        }
    }
}
