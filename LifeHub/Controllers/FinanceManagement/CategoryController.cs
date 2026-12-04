using System.Linq;
using LifeHub.BusinessLogicLayer.FinanceManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.FinanceManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers.FinanceManagement;

[Authorize]
public class CategoryController : Controller
{
    private readonly CategoryService _categoryService;

    public CategoryController(CategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    // GET: /Category
    public async Task<IActionResult> Index()
    {
        int userId = User.GetUserId();
        var categoryViewModels = await _categoryService.GetCategoryPageItemsAsync(userId);
        return View("~/Views/Finance/Category.cshtml", categoryViewModels);
    }

    // GET: /Category/Create
    [HttpGet]
    public IActionResult Create()
    {
        return RedirectToAction(nameof(Index));
    }

    // POST: /Category/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CategoryViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var err = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault();
            TempData["ErrorMessage"] = err ?? "Thông tin danh mục không hợp lệ. Hãy kiểm tra tên, loại và màu.";
            return RedirectToAction(nameof(Index));
        }

        int userId = User.GetUserId();
        var type = string.Equals(model.Type, "Income", StringComparison.OrdinalIgnoreCase) ? "Income" : "Expense";

        var category = await _categoryService.CreateAsync(
            userId,
            model.Name,
            type,
            model.Icon,
            model.Color,
            model.ParentId
        );

        if (category == null)
        {
            TempData["ErrorMessage"] = "Không thể tạo danh mục. Tên danh mục đã tồn tại hoặc dữ liệu không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        if (type == "Expense" && model.MonthlyLimit is > 0)
        {
            var budgetErr = await _categoryService.UpsertMonthlyBudgetAsync(userId, category.Id, model.MonthlyLimit);
            if (budgetErr != null)
            {
                TempData["ErrorMessage"] = $"Đã tạo danh mục \"{category.Name}\" nhưng chưa đặt được hạn mức: {budgetErr}";
                return RedirectToAction(nameof(Index));
            }
        }

        TempData["SuccessMessage"] = $"Đã thêm danh mục \"{category.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Category/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        int userId = User.GetUserId();

        var category = await _categoryService.GetByIdAsync(id, userId);

        if (category == null ||
            category.UserId != userId ||
            category.IsDefault)
        {
            return NotFound();
        }

        var model = new CategoryViewModel
        {
            Id = category.Id,
            Name = category.Name,
            Type = category.Type,
            Icon = category.Icon,
            Color = category.Color,
            ParentId = category.ParentId
        };

        return RedirectToAction(nameof(Index));
    }

    // POST: /Category/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CategoryViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var err = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault();
            TempData["ErrorMessage"] = err ?? "Thông tin chỉnh sửa danh mục không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        int userId = User.GetUserId();
        var type = string.Equals(model.Type, "Income", StringComparison.OrdinalIgnoreCase) ? "Income" : "Expense";

        bool success = await _categoryService.UpdateAsync(
            model.Id,
            userId,
            model.Name,
            type,
            model.Icon,
            model.Color,
            model.ParentId
        );

        if (!success)
        {
            TempData["ErrorMessage"] = "Không thể cập nhật danh mục (danh mục mặc định không thể sửa hoặc tên đã tồn tại).";
            return RedirectToAction(nameof(Index));
        }

        var budgetErr = await _categoryService.UpsertMonthlyBudgetAsync(
            userId,
            model.Id,
            type == "Expense" ? model.MonthlyLimit : null);
        if (budgetErr != null && type == "Expense")
        {
            TempData["ErrorMessage"] = $"Đã cập nhật danh mục nhưng lỗi hạn mức: {budgetErr}";
            return RedirectToAction(nameof(Index));
        }

        TempData["SuccessMessage"] = $"Đã cập nhật danh mục \"{model.Name.Trim()}\".";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Category/SetBudget
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetBudget(int id, decimal? monthlyLimit)
    {
        if (id <= 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn danh mục chi tiêu cần đặt ngân sách.";
            return RedirectToAction(nameof(Index));
        }

        int userId = User.GetUserId();
        var error = await _categoryService.UpsertMonthlyBudgetAsync(userId, id, monthlyLimit);
        if (error != null)
        {
            TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(Index));
        }

        TempData["SuccessMessage"] = (!monthlyLimit.HasValue || monthlyLimit.Value == 0m)
            ? "Đã bỏ hạn mức ngân sách cho danh mục."
            : "Đã lưu hạn mức ngân sách tháng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, bool confirm = false)
    {
        int userId = User.GetUserId();
        var category = await _categoryService.GetByIdAsync(id, userId);
        if (category == null || category.UserId != userId || category.IsDefault) return NotFound();
        return RedirectToAction(nameof(Index));
    }

    // POST: /Category/Delete/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(CategoryViewModel model)
    {
        int userId = User.GetUserId();

        bool success = await _categoryService.DeleteAsync(model.Id, userId);

        if (!success)
        {
            TempData["ErrorMessage"] = "Không thể xóa danh mục (danh mục mặc định hoặc còn danh mục con).";
            return RedirectToAction(nameof(Index));
        }

        TempData["SuccessMessage"] = "Đã xóa danh mục thành công.";
        return RedirectToAction(nameof(Index));
    }
}
