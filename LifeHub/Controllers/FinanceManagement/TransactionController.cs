using LifeHub.BusinessLogicLayer.FinanceManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.FinanceManagement;
using LifeHub.Models.ViewModels.FinanceModules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers.FinanceManagement;

[Authorize]
public class TransactionController : Controller
{
    private readonly TransactionService _transactionService;

    public TransactionController(TransactionService transactionService)
    {
        _transactionService = transactionService;
    }

[HttpGet]
    public async Task<IActionResult> Index(
        string? Month,
        string? Type,
        int? CategoryId,
        int? WalletId,
        DateOnly? From,
        DateOnly? To,
        string? Q)
    {
        var model = await _transactionService.GetListAsync(
            User.GetUserId(), Month, Type, CategoryId, WalletId, From, To, Q);
        ViewBag.Wallets = model.Wallets;
        ViewBag.Categories = model.Categories;
        ViewBag.SavingsGoals = model.SavingsGoals;
        return View("~/Views/Finance/Transaction.cshtml", model);
    }

    // GET: /Transaction/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return RedirectToAction(nameof(Index));
    }

    // POST: /Transaction/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Microsoft.AspNetCore.Http.IFormCollection form)
    {
        int userId = User.GetUserId();
        var model = new TransactionCreateViewModel();
        var prefix = Request.Form.Keys.Any(k => k.StartsWith("CreateTransaction.", StringComparison.Ordinal));
        await TryUpdateModelAsync(model, prefix ? "CreateTransaction" : string.Empty);
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Thông tin giao dịch chưa hợp lệ. Hãy kiểm tra loại giao dịch, ví, số tiền và ngày.";
            return RedirectToCreateReturn(form["ReturnTo"]);
        }
        var transaction = await _transactionService.CreateAsync(userId, model.TransactionType, model.WalletId,
            model.ToWalletId, model.CategoryId, model.SavingsGoalId, model.Amount, model.TransactionDate, model.Note);
        if (transaction == null)
        {
            ModelState.AddModelError(string.Empty, "Không thể lưu giao dịch. Hãy kiểm tra ví, danh mục, số dư và dữ liệu.");
            TempData["ErrorMessage"] = "Không thể lưu giao dịch. Hãy kiểm tra ví, danh mục, số dư và dữ liệu.";
            return RedirectToCreateReturn(form["ReturnTo"]);
        }
        TempData["SuccessMessage"] = "Đã lưu giao dịch.";
        return RedirectToAction("Index", "Finance");
    }

    private IActionResult RedirectToCreateReturn(string? returnTo) =>
        string.Equals(returnTo, "list", StringComparison.OrdinalIgnoreCase)
            ? RedirectToAction(nameof(Index))
            : RedirectToAction("Index", "Finance");

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        if (!await _transactionService.ExistsEditableAsync(User.GetUserId(), id)) return NotFound();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(SaveTransactionInput input, string? ReturnTo)
    {
        var userId=User.GetUserId();
        if(!ModelState.IsValid||input.Amount<=0||input.Type is not ("income" or "expense" or "Income" or "Expense"))
        {TempData["ErrorMessage"]="Thông tin chỉnh sửa giao dịch không hợp lệ. Hãy kiểm tra tên, loại, ví, số tiền và ngày.";return RedirectToCreateReturn(ReturnTo);}
        input.Type=input.Type.Equals("income",StringComparison.OrdinalIgnoreCase)?"Income":"Expense";
        if(!await _transactionService.UpdateAsync(userId,input))
        {TempData["ErrorMessage"]="Không thể cập nhật giao dịch. Hãy kiểm tra quyền sở hữu, danh mục và số dư.";return RedirectToCreateReturn(ReturnTo);}
        TempData["SuccessMessage"]="Đã cập nhật giao dịch.";return RedirectToCreateReturn(ReturnTo);
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _transactionService.ExistsAsync(User.GetUserId(), id)) return NotFound();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(SaveTransactionInput input)
    {
        var userId=User.GetUserId();if(!await _transactionService.DeleteAsync(userId,input.Id))return NotFound();
        TempData["SuccessMessage"]="Đã xóa giao dịch và cân đối lại số dư.";return RedirectToAction(nameof(Index));
    }

}

