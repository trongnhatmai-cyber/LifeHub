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

        var categories = await _categoryService.GetAllAsync(userId);

        var categoryViewModels = categories.Select(c => new CategoryViewModel
        {
            Id = c.Id,
            Name = c.Name,
            Type = c.Type,
            Icon = c.Icon,
            Color = c.Color,
            ParentId = c.ParentId,

            Spent = 0,
            Limit = 0
        }).ToList();

        return View(
            "~/Views/Finance/Category.cshtml",
            categoryViewModels
        );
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
        {TempData["ErrorMessage"]="Thông tin danh mục không hợp lệ. Hãy kiểm tra tên, loại và màu.";return RedirectToAction(nameof(Index));}

        int userId = User.GetUserId();

        var category = await _categoryService.CreateAsync(
            userId,
            model.Name,
            model.Type,
            model.Icon,
            model.Color,
            model.ParentId
        );

        if (category == null)
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể tạo danh mục. Vui lòng kiểm tra dữ liệu hoặc tên danh mục đã tồn tại."
            );

            TempData["ErrorMessage"]="Không thể tạo danh mục. Hãy kiểm tra dữ liệu hoặc tên danh mục đã tồn tại.";
            return RedirectToAction(nameof(Index));
        }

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
        {TempData["ErrorMessage"]="Thông tin chỉnh sửa danh mục không hợp lệ.";return RedirectToAction(nameof(Index));}

        int userId = User.GetUserId();

        bool success = await _categoryService.UpdateAsync(
            model.Id,
            userId,
            model.Name,
            model.Type,
            model.Icon,
            model.Color,
            model.ParentId
        );

        if (!success)
        {
            ModelState.AddModelError(
                string.Empty,
                "Không thể cập nhật danh mục. Vui lòng kiểm tra dữ liệu."
            );

            TempData["ErrorMessage"]="Không thể cập nhật danh mục. Hãy kiểm tra dữ liệu.";
            return RedirectToAction(nameof(Index));
        }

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
        {TempData["ErrorMessage"]="Không thể xóa danh mục vì danh mục đang được sử dụng.";return RedirectToAction(nameof(Index));}

        return RedirectToAction(nameof(Index));
    }
}
