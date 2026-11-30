using LifeHub.BusinessLogicLayer.FinanceManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.FinanceModules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers
{
    [Authorize]
    public class SavingGoalController : Controller
    {
        private readonly SavingGoalService _savingGoalService;
        public SavingGoalController(SavingGoalService savingGoalService) => _savingGoalService = savingGoalService;
        // GET /SavingGoal?status=active|achieved|all
        public async Task<IActionResult> Index(string? status)
        {
            ViewData["Title"] = "Mục tiêu tiết kiệm";
            ViewData["ActivePage"] = "SavingGoal";

            var model = await _savingGoalService.GetPageAsync(User.GetUserId(), status);
            return View("~/Views/Finance/SavingGoal.cshtml", model);
        }

        [HttpGet]
        public IActionResult Create() => RedirectToAction(nameof(Index));

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!await _savingGoalService.ExistsAsync(User.GetUserId(), id)) return NotFound();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await _savingGoalService.ExistsAsync(User.GetUserId(), id)) return NotFound();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Contribute(int id)
        {
            if (!await _savingGoalService.ExistsAsync(User.GetUserId(), id, activeOnly: true)) return NotFound();
            return RedirectToAction(nameof(Index));
        }

        // POST /SavingGoal/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SaveSavingGoalInput input)
        {
            if (!ModelState.IsValid || await _savingGoalService.CreateAsync(User.GetUserId(), input) != SavingGoalOperationResult.Success)
            { TempData["ErrorMessage"] = "Thông tin mục tiêu không hợp lệ. Hãy kiểm tra tên, số tiền, thời hạn và màu."; return RedirectToAction(nameof(Index)); }
            TempData["SuccessMessage"] = "Đã tạo mục tiêu.";
            return RedirectToAction(nameof(Index));
        }

        // POST /SavingGoal/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(SaveSavingGoalInput input)
        {
            if (!ModelState.IsValid) { TempData["ErrorMessage"] = "Thông tin chỉnh sửa mục tiêu không hợp lệ."; return RedirectToAction(nameof(Index)); }
            var result = await _savingGoalService.UpdateAsync(User.GetUserId(), input);
            if (result == SavingGoalOperationResult.NotFound) return NotFound();
            if (result != SavingGoalOperationResult.Success)
            { TempData["ErrorMessage"] = "Thông tin chỉnh sửa mục tiêu không hợp lệ."; return RedirectToAction(nameof(Index)); }
            TempData["SuccessMessage"] = "Đã cập nhật mục tiêu.";
            return RedirectToAction(nameof(Index));
        }

        // POST /SavingGoal/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(SaveSavingGoalInput input)
        {
            var result = await _savingGoalService.DeleteAsync(User.GetUserId(), input.Id);
            if (result == SavingGoalOperationResult.NotFound) return NotFound();
            if (result != SavingGoalOperationResult.Success)
            { TempData["ErrorMessage"] = "Mục tiêu đã có đóng góp nên không thể xóa."; return RedirectToAction(nameof(Index)); }
            TempData["SuccessMessage"] = "Đã xóa mục tiêu.";
            return RedirectToAction(nameof(Index));
        }

        // POST /SavingGoal/Contribute
        // Ghi khoản đóng góp, cập nhật số dư ví và tiến độ mục tiêu trong cùng một transaction DB.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Contribute(ContributeInput input)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"]="Hãy kiểm tra ví nguồn và số tiền muốn nạp.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _savingGoalService.ContributeAsync(
                User.GetUserId(), input, DateOnly.FromDateTime(DateTime.Today));
            if (result == SavingGoalOperationResult.NotFound) return NotFound();
            if (result != SavingGoalOperationResult.Success)
            {
                TempData["ErrorMessage"] = result == SavingGoalOperationResult.InsufficientBalance
                    ? "Số dư ví nguồn không đủ cho khoản đóng góp này."
                    : "Hãy chọn một ví nguồn hợp lệ và nhập số tiền phù hợp.";
                return RedirectToAction(nameof(Index));
            }
            TempData["SuccessMessage"] = "Đã ghi nhận đóng góp.";
            return RedirectToAction(nameof(Index));
        }
    }
}
