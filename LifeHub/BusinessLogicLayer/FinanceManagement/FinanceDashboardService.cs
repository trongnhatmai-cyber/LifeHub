using LifeHub.DataAccessLayer;
using LifeHub.Models.ViewModels.FinanceManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.FinanceManagement;

public sealed class FinanceDashboardService
{
    private readonly ApplicationDbContext _context;

    public FinanceDashboardService(ApplicationDbContext context) => _context = context;

    public async Task<FinanceViewModel> GetOverviewAsync(int userId, DateOnly today)
    {
        var month = today.Month;
        var year = today.Year;
        var transactions = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.TransactionDate.Month == month && t.TransactionDate.Year == year)
            .OrderByDescending(t => t.TransactionDate).ToListAsync();
        var categories = await _context.Categories.AsNoTracking()
            .Where(c => c.UserId == null || c.UserId == userId).ToListAsync();
        var budgets = await _context.Budgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.Month == month && b.Year == year).ToListAsync();
        var savingGoals = await _context.SavingsGoals.AsNoTracking().Where(g => g.UserId == userId).ToListAsync();

        var totalIncome = transactions.Where(t => t.TransactionType == "Income").Sum(t => t.Amount);
        var totalExpense = transactions.Where(t => t.TransactionType == "Expense").Sum(t => t.Amount);
        var totalSaving = savingGoals.Sum(g => g.CurrentAmount ?? 0m);
        var totalTarget = savingGoals.Sum(g => g.TargetAmount);

        var wallets = await _context.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId && w.IsActive).OrderBy(w => w.Name)
            .Select(w => new FinanceWalletOptionViewModel { Id = w.Id, Name = w.Name, Balance = w.InitialBalance })
            .ToListAsync();
        var savingsGoalOptions = await _context.SavingsGoals.AsNoTracking()
            .Where(g => g.UserId == userId && !g.IsAchieved).OrderBy(g => g.Title)
            .Select(g => new FinanceSavingsGoalOptionViewModel { Id = g.Id, Name = g.Title })
            .ToListAsync();

        return new FinanceViewModel
        {
            TotalIncome = totalIncome,
            TotalExpense = totalExpense,
            TotalSaving = totalSaving,
            MonthlyBudget = budgets.Sum(b => b.LimitAmount),
            SavingGoal = savingGoals.Where(g => !g.IsAchieved).Sum(g => g.TargetAmount),
            SavingProgress = totalTarget > 0 ? Math.Round(totalSaving / totalTarget * 100, 2) : 0,
            Categories = categories.Select(category =>
            {
                var budget = budgets.FirstOrDefault(b => b.CategoryId == category.Id);
                var spent = transactions.Where(t => t.CategoryId == category.Id && t.TransactionType == "Expense")
                    .Sum(t => t.Amount);
                return new FinanceCategoryViewModel
                {
                    Id = category.Id, Name = category.Name, Type = category.Type,
                    Spent = spent, Limit = budget?.LimitAmount ?? 0
                };
            }).ToList(),
            Transactions = transactions.Select(transaction =>
            {
                var categoryName = categories.FirstOrDefault(c => c.Id == transaction.CategoryId)?.Name;
                return new FinanceTransactionViewModel
                {
                    Id = transaction.Id,
                    CategoryId = transaction.CategoryId,
                    Type = transaction.TransactionType,
                    Name = transaction.Note ?? categoryName ?? "Giao dịch",
                    Category = categoryName ?? "Chưa phân loại",
                    Date = transaction.TransactionDate.ToDateTime(TimeOnly.MinValue),
                    Amount = transaction.Amount
                };
            }).ToList(),
            WalletOptions = wallets,
            SavingsGoalOptions = savingsGoalOptions
        };
    }
}
