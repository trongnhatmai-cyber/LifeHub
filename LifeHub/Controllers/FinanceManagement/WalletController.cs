using LifeHub.BusinessLogicLayer.FinanceManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.FinanceModules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers
{
    [Authorize]
    public class WalletController : Controller
    {
        private readonly WalletService _walletService;
        public WalletController(WalletService walletService) => _walletService = walletService;
        // GET /Wallet
        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Ví và tài khoản";
            ViewData["ActivePage"] = "Wallet";

            var model = await _walletService.GetPageAsync(User.GetUserId(),
                new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1));
            return View("~/Views/Finance/Wallet.cshtml", model);
        }

        [HttpGet]
        public IActionResult Create() => RedirectToAction(nameof(Index));

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            if (!await _walletService.ExistsAsync(User.GetUserId(), id)) return NotFound();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            if (!await _walletService.ExistsAsync(User.GetUserId(), id)) return NotFound();
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Transfer()
        {
            return RedirectToAction(nameof(Index));
        }

        // POST /Wallet/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SaveWalletInput input)
        {
            if (!ModelState.IsValid || !await _walletService.CreateAsync(User.GetUserId(), input))
            { TempData["ErrorMessage"] = "Thông tin ví không hợp lệ. Hãy kiểm tra tên, loại ví, số dư ban đầu và màu."; return RedirectToAction(nameof(Index)); }
            TempData["SuccessMessage"] = "Đã tạo ví.";
            return RedirectToAction(nameof(Index));
        }

        // POST /Wallet/Edit: chỉ cập nhật thông tin ví, giữ nguyên số dư.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(SaveWalletInput input)
        {
            if (!ModelState.IsValid) { TempData["ErrorMessage"] = "Thông tin chỉnh sửa ví không hợp lệ."; return RedirectToAction(nameof(Index)); }
            var result = await _walletService.UpdateAsync(User.GetUserId(), input);
            if (result == WalletOperationResult.NotFound) return NotFound();
            if (result != WalletOperationResult.Success) { TempData["ErrorMessage"] = "Thông tin chỉnh sửa ví không hợp lệ."; return RedirectToAction(nameof(Index)); }
            TempData["SuccessMessage"] = "Đã cập nhật ví.";
            return RedirectToAction(nameof(Index));
        }

        // POST /Wallet/Delete: chỉ xóa ví chưa có số dư và chưa phát sinh giao dịch.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(SaveWalletInput input)
        {
            var result = await _walletService.DeleteAsync(User.GetUserId(), input.Id);
            if (result == WalletOperationResult.NotFound) return NotFound();
            if (result != WalletOperationResult.Success)
            { TempData["ErrorMessage"] = "Chỉ có thể xóa ví chưa có số dư và chưa phát sinh giao dịch."; return RedirectToAction(nameof(Index)); }
            TempData["SuccessMessage"] = "Đã xóa ví.";
            return RedirectToAction(nameof(Index));
        }

        // POST /Wallet/Transfer: chuyển số dư và ghi giao dịch trong cùng một transaction DB.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Transfer(TransferInput input)
        {
            if (!ModelState.IsValid)
            { TempData["ErrorMessage"] = "Hãy chọn hai ví khác nhau và nhập số tiền hợp lệ."; return RedirectToAction(nameof(Index)); }
            var result = await _walletService.TransferAsync(User.GetUserId(), input, DateOnly.FromDateTime(DateTime.Today));
            if (result != WalletOperationResult.Success)
            {
                TempData["ErrorMessage"] = result == WalletOperationResult.InsufficientBalance
                    ? "Số dư ví nguồn không đủ để chuyển."
                    : "Không thể chuyển tiền. Hãy kiểm tra quyền sở hữu, tiền tệ và hai ví đã chọn.";
                return RedirectToAction(nameof(Index));
            }
            TempData["SuccessMessage"] = "Đã chuyển tiền.";
            return RedirectToAction(nameof(Index));
        }
    }
}
