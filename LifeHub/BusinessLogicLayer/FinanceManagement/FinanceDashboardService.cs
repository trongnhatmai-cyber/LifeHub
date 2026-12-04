using LifeHub.DataAccessLayer;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.ViewModels.FinanceManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.FinanceManagement;

public sealed class FinanceDashboardService
{
    private static readonly string[] DayLabels = { "T2", "T3", "T4", "T5", "T6", "T7", "CN" };
    private readonly ApplicationDbContext _context;

    public FinanceDashboardService(ApplicationDbContext context) => _context = context;

    public async Task<FinanceViewModel> GetOverviewAsync(int userId, DateOnly today)
    {
        var month = today.Month;
        var year = today.Year;
        var currentMonthStart = new DateOnly(year, month, 1);
        var currentMonthEnd = currentMonthStart.AddMonths(1).AddDays(-1);
        var sixMonthsStart = currentMonthStart.AddMonths(-5);
        var currentWeekStart = WeekStart(today);
        var fourWeeksStart = currentWeekStart.AddDays(-21);
        var historyStart = sixMonthsStart < fourWeeksStart ? sixMonthsStart : fourWeeksStart;

        var recentTransactions = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.TransactionDate >= historyStart)
            .OrderByDescending(t => t.TransactionDate)
            .ThenByDescending(t => t.CreatedAt)
            .ToListAsync();

        var monthTransactions = recentTransactions
            .Where(t => t.TransactionDate >= currentMonthStart && t.TransactionDate <= currentMonthEnd)
            .ToList();

        var categories = await _context.Categories.AsNoTracking()
            .Where(c => c.UserId == null || c.UserId == userId)
            .OrderBy(c => c.Name)
            .ToListAsync();
        var categoryLookup = categories.ToDictionary(c => c.Id);

        var budgets = await _context.Budgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.Month == month && b.Year == year)
            .ToListAsync();

        var savingGoals = await _context.SavingsGoals.AsNoTracking()
            .Where(g => g.UserId == userId)
            .OrderBy(g => g.IsAchieved)
            .ThenBy(g => g.Deadline == null)
            .ThenBy(g => g.Deadline)
            .ThenBy(g => g.Title)
            .ToListAsync();

        var allWallets = await _context.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId)
            .OrderBy(w => w.Name)
            .ToListAsync();
        var walletLookup = allWallets.ToDictionary(w => w.Id);

        var walletOptions = allWallets
            .Where(w => w.IsActive)
            .Select(w => new FinanceWalletOptionViewModel { Id = w.Id, Name = w.Name, Balance = w.InitialBalance })
            .ToList();

        var savingsGoalOptions = savingGoals
            .Where(g => !g.IsAchieved)
            .OrderBy(g => g.Title)
            .Select(g => new FinanceSavingsGoalOptionViewModel { Id = g.Id, Name = g.Title })
            .ToList();

        var totalIncome = monthTransactions.Where(IsIncome).Sum(t => t.Amount);
        var totalExpense = monthTransactions.Where(IsExpense).Sum(t => t.Amount);
        var totalSaving = savingGoals.Sum(g => g.CurrentAmount ?? 0m);
        var totalTarget = savingGoals.Sum(g => g.TargetAmount);

        var spentByCategory = monthTransactions
            .Where(t => t.CategoryId.HasValue && IsExpense(t))
            .GroupBy(t => t.CategoryId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        var budgetByCategory = budgets.ToDictionary(b => b.CategoryId);

        var categoryBudgets = budgets
            .Select(b =>
            {
                var catName = categoryLookup.TryGetValue(b.CategoryId, out var cat) ? cat.Name : "Danh mục";
                var spent = spentByCategory.GetValueOrDefault(b.CategoryId);
                return new BudgetViewModel
                {
                    Id = b.Id,
                    CategoryId = b.CategoryId,
                    Category = catName,
                    Limit = b.LimitAmount,
                    Spent = spent,
                    Month = b.Month,
                    Year = b.Year
                };
            })
            .OrderByDescending(b => b.UsagePercent)
            .ThenBy(b => b.Category)
            .ToList();

        var monthlyBudgetDetails = new MonthlyBudgetViewModel
        {
            Month = month,
            Year = year,
            Limit = categoryBudgets.Sum(b => b.Limit),
            Spent = categoryBudgets.Sum(b => b.Spent),
            CategoryBudgets = categoryBudgets
        };

        var savingGoalItems = savingGoals
            .Select(g => new SavingGoalViewModel
            {
                Id = g.Id,
                Title = g.Title,
                TargetAmount = g.TargetAmount,
                CurrentAmount = g.CurrentAmount ?? 0m,
                Deadline = g.Deadline?.ToDateTime(TimeOnly.MinValue)
            })
            .ToList();

        var cashFlow = BuildCashFlow(recentTransactions, currentMonthStart, currentWeekStart);

        var categoryItems = categories
            .Select(category =>
            {
                budgetByCategory.TryGetValue(category.Id, out var budget);
                var spent = spentByCategory.GetValueOrDefault(category.Id);
                return new FinanceCategoryViewModel
                {
                    Id = category.Id,
                    Name = category.Name,
                    Type = category.Type,
                    Spent = spent,
                    Limit = budget?.LimitAmount ?? 0m
                };
            })
            .ToList();

        var transactionItems = recentTransactions
            .Take(200)
            .Select(transaction =>
            {
                categoryLookup.TryGetValue(transaction.CategoryId ?? 0, out var cat);
                var isTransfer = IsTransfer(transaction);
                var categoryName = cat?.Name ?? (isTransfer ? "Chuyển tiền" : "Chưa phân loại");
                var defaultName = IsIncome(transaction) ? "Thu nhập" : isTransfer ? "Chuyển tiền" : "Chi tiêu";

                walletLookup.TryGetValue(transaction.WalletId, out var sourceWallet);
                var walletName = sourceWallet?.Name ?? "Không xác định";
                if (isTransfer && transaction.ToWalletId.HasValue &&
                    walletLookup.TryGetValue(transaction.ToWalletId.Value, out var targetWallet))
                {
                    walletName = $"{walletName} → {targetWallet.Name}";
                }

                return new FinanceTransactionViewModel
                {
                    Id = transaction.Id,
                    CategoryId = transaction.CategoryId,
                    Type = transaction.TransactionType,
                    Name = !string.IsNullOrWhiteSpace(transaction.Note) ? transaction.Note : cat?.Name ?? defaultName,
                    Category = categoryName,
                    WalletName = walletName,
                    Date = transaction.TransactionDate.ToDateTime(TimeOnly.MinValue),
                    Amount = transaction.Amount
                };
            })
            .ToList();

        return new FinanceViewModel
        {
            TotalIncome = totalIncome,
            TotalExpense = totalExpense,
            TotalSaving = totalSaving,
            MonthlyBudget = monthlyBudgetDetails.Limit,
            SavingGoal = savingGoals.Where(g => !g.IsAchieved).Sum(g => g.TargetAmount),
            SavingProgress = totalTarget > 0 ? Math.Round(totalSaving / totalTarget * 100m, 2) : 0m,
            MonthlyBudgetDetails = monthlyBudgetDetails,
            SavingGoals = savingGoalItems,
            CashFlow = cashFlow,
            Categories = categoryItems,
            Transactions = transactionItems,
            WalletOptions = walletOptions,
            SavingsGoalOptions = savingsGoalOptions
        };
    }

    private static CashFlowViewModel BuildCashFlow(
        List<Transaction> transactions,
        DateOnly currentMonthStart,
        DateOnly currentWeekStart)
    {
        var realTransactions = transactions.Where(t => IsIncome(t) || IsExpense(t)).ToList();

        var monthlyData = new List<CashFlowPointViewModel>(6);
        for (var offset = -5; offset <= 0; offset++)
        {
            var mStart = currentMonthStart.AddMonths(offset);
            var mEnd = mStart.AddMonths(1).AddDays(-1);
            var inMonth = realTransactions.Where(t => t.TransactionDate >= mStart && t.TransactionDate <= mEnd);
            monthlyData.Add(new CashFlowPointViewModel
            {
                Date = mStart.ToDateTime(TimeOnly.MinValue),
                Label = $"T{mStart.Month}/{mStart.Year % 100:00}",
                Income = inMonth.Where(IsIncome).Sum(t => t.Amount),
                Expense = inMonth.Where(IsExpense).Sum(t => t.Amount)
            });
        }

        var weeklyData = new List<CashFlowWeekViewModel>(4);
        for (var w = 0; w < 4; w++)
        {
            var wStart = currentWeekStart.AddDays(-7 * w);
            var wEnd = wStart.AddDays(6);
            var days = new List<CashFlowPointViewModel>(7);
            for (var d = 0; d < 7; d++)
            {
                var date = wStart.AddDays(d);
                var inDay = realTransactions.Where(t => t.TransactionDate == date);
                days.Add(new CashFlowPointViewModel
                {
                    Date = date.ToDateTime(TimeOnly.MinValue),
                    Label = DayLabels[d],
                    Income = inDay.Where(IsIncome).Sum(t => t.Amount),
                    Expense = inDay.Where(IsExpense).Sum(t => t.Amount)
                });
            }

            weeklyData.Add(new CashFlowWeekViewModel
            {
                WeekStart = wStart.ToDateTime(TimeOnly.MinValue),
                WeekEnd = wEnd.ToDateTime(TimeOnly.MinValue),
                Label = w == 0
                    ? $"Tuần này ({wStart:dd/MM} – {wEnd:dd/MM})"
                    : $"{wStart:dd/MM} – {wEnd:dd/MM}",
                Days = days
            });
        }

        return new CashFlowViewModel
        {
            MonthlyData = monthlyData,
            WeeklyData = weeklyData
        };
    }

    private static DateOnly WeekStart(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    private static bool IsIncome(Transaction t) =>
        string.Equals(t.TransactionType, "Income", StringComparison.OrdinalIgnoreCase);

    private static bool IsExpense(Transaction t) =>
        string.Equals(t.TransactionType, "Expense", StringComparison.OrdinalIgnoreCase);

    private static bool IsTransfer(Transaction t) =>
        string.Equals(t.TransactionType, "Transfer", StringComparison.OrdinalIgnoreCase);
}
