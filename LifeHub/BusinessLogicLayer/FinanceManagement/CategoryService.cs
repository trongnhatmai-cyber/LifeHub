
using LifeHub.DataAccessLayer;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.ViewModels.FinanceManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.FinanceManagement;

public class CategoryService
{
    private readonly ApplicationDbContext _context;

    public CategoryService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Category>> GetAllAsync(int userId)
    {
        return await _context.Categories
            .Where(c => c.UserId == null || c.UserId == userId)
            .OrderBy(c => c.Name)
            .ToListAsync();
    }

    // Tổng hợp danh mục kèm trạng thái mặc định, hạn mức và số tiền đã chi trong tháng hiện tại
    public async Task<List<CategoryViewModel>> GetCategoryPageItemsAsync(int userId)
    {
        var today = DateTime.Today;
        var categories = await GetAllAsync(userId);
        var budgets = await _context.Budgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.Month == today.Month && b.Year == today.Year)
            .ToListAsync();
        var amountByCategory = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId
                && t.CategoryId != null
                && (t.TransactionType == "Expense" || t.TransactionType == "Income")
                && t.TransactionDate.Month == today.Month
                && t.TransactionDate.Year == today.Year)
            .GroupBy(t => t.CategoryId!.Value)
            .Select(g => new { CategoryId = g.Key, Total = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Total);

        return categories.Select(c =>
        {
            var budget = budgets.FirstOrDefault(b => b.CategoryId == c.Id);
            var spent = amountByCategory.TryGetValue(c.Id, out var total) ? total : 0m;
            var limit = budget?.LimitAmount ?? 0m;
            return new CategoryViewModel
            {
                Id = c.Id,
                Name = c.Name,
                Type = c.Type,
                Icon = c.Icon,
                Color = c.Color,
                ParentId = c.ParentId,
                IsDefault = c.IsDefault || c.UserId == null,
                Spent = spent,
                SpentThisMonth = spent,
                Limit = limit,
                MonthlyLimit = budget?.LimitAmount
            };
        }).ToList();
    }

    // Thiết lập hoặc gỡ hạn mức chi tiêu tháng hiện tại cho danh mục chi tiêu
    public async Task<string?> UpsertMonthlyBudgetAsync(int userId, int categoryId, decimal? monthlyLimit)
    {
        var category = await GetByIdAsync(categoryId, userId);
        if (category == null)
            return "Không tìm thấy danh mục hoặc bạn không có quyền thao tác.";

        if (!string.Equals(category.Type, "Expense", StringComparison.OrdinalIgnoreCase))
            return "Chỉ có thể thiết lập ngân sách cho danh mục chi tiêu.";

        if (monthlyLimit.HasValue && monthlyLimit.Value < 0)
            return "Hạn mức ngân sách không được nhỏ hơn 0.";

        var today = DateTime.Today;
        var existing = await _context.Budgets.FirstOrDefaultAsync(b =>
            b.UserId == userId && b.CategoryId == categoryId && b.Month == today.Month && b.Year == today.Year);

        if (!monthlyLimit.HasValue || monthlyLimit.Value == 0m)
        {
            if (existing != null)
            {
                _context.Budgets.Remove(existing);
                await _context.SaveChangesAsync();
            }
            return null;
        }

        if (existing != null)
        {
            existing.LimitAmount = monthlyLimit.Value;
        }
        else
        {
            _context.Budgets.Add(new Budget
            {
                UserId = userId,
                CategoryId = categoryId,
                LimitAmount = monthlyLimit.Value,
                Month = today.Month,
                Year = today.Year,
                AlertThresholdPercent = 80
            });
        }

        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<Category?> GetByIdAsync(int id, int userId)
    {
        return await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                (c.UserId == null || c.UserId == userId)
            );
    }
    
    public async Task<Category?> CreateAsync(
        int userId,
        string name,
        string type,
        string? icon,
        string? color,
        int? parentId)
    {
        name = name.Trim();
        type = type.Trim();

        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(type))
            return null;

        if (!await IsValidParentAsync(parentId, userId, type))
            return null;

        bool duplicate = await _context.Categories.AnyAsync(c =>
            (c.UserId == null || c.UserId == userId) &&
            c.Name == name &&
            c.Type == type &&
            c.ParentId == parentId
        );

        if (duplicate)
            return null;

        var category = new Category
        {
            UserId = userId,
            ParentId = parentId,
            Name = name,
            Type = type,
            Icon = icon,
            Color = color,
            IsDefault = false
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        return category;
    }

    public async Task<bool> UpdateAsync(
        int id,
        int userId,
        string name,
        string type,
        string? icon,
        string? color,
        int? parentId)
    {
        name = name.Trim();
        type = type.Trim();

        if (string.IsNullOrWhiteSpace(name) ||
            string.IsNullOrWhiteSpace(type))
            return false;

        var category = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.UserId == userId &&
                !c.IsDefault
            );

        if (category == null)
            return false;

        if (parentId == id)
            return false;

        if (!await IsValidParentAsync(parentId, userId, type))
            return false;

        bool duplicate = await _context.Categories.AnyAsync(c =>
            c.Id != id &&
            (c.UserId == null || c.UserId == userId) &&
            c.Name == name &&
            c.Type == type &&
            c.ParentId == parentId
        );

        if (duplicate)
            return false;

        category.Name = name;
        category.Type = type;
        category.Icon = icon;
        category.Color = color;
        category.ParentId = parentId;

        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> DeleteAsync(int id, int userId)
    {
        var category = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == id &&
                c.UserId == userId &&
                !c.IsDefault
            );

        if (category == null)
            return false;

        bool hasChildren = await _context.Categories
            .AnyAsync(c => c.ParentId == id);

        if (hasChildren)
            return false;

        var budgets = await _context.Budgets
            .Where(b => b.CategoryId == id && b.UserId == userId)
            .ToListAsync();
        if (budgets.Count > 0)
            _context.Budgets.RemoveRange(budgets);

        var transactions = await _context.Transactions
            .Where(t => t.CategoryId == id && t.UserId == userId)
            .ToListAsync();

        foreach (var transaction in transactions)
        {
            transaction.CategoryId = null;
        }

        _context.Categories.Remove(category);

        await _context.SaveChangesAsync();

        return true;
    }

    private async Task<bool> IsValidParentAsync(
        int? parentId,
        int userId,
        string type)
    {
        if (parentId == null)
            return true;

        var parent = await _context.Categories
            .FirstOrDefaultAsync(c =>
                c.Id == parentId &&
                (c.UserId == null || c.UserId == userId)
            );

        if (parent == null)
            return false;

        return parent.Type == type;
    }
}
