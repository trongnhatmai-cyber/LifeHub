using System.Data;
using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.DataAccessLayer;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.ViewModels.FinanceModules;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.FinanceManagement;

public enum SavingGoalOperationResult { Success, NotFound, Invalid, InsufficientBalance, HasContributions }

public sealed class SavingGoalService
{
    private readonly ApplicationDbContext _context;
    private readonly AchievementService _achievements;

    public SavingGoalService(ApplicationDbContext context, AchievementService achievements)
    {
        _context = context;
        _achievements = achievements;
    }

    public async Task<SavingGoalPageViewModel> GetPageAsync(int userId, string? requestedStatus)
    {
        var goals = await _context.SavingsGoals.AsNoTracking().Where(g => g.UserId == userId)
            .OrderBy(g => g.Deadline).ToListAsync();
        var wallets = await _context.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId && w.IsActive)
            .Select(w => new WalletOption
            {
                Id = w.Id, Name = w.Name, Kind = w.WalletType.ToLowerInvariant(), Balance = w.InitialBalance
            }).ToListAsync();
        var status = (requestedStatus ?? "active").ToLowerInvariant();
        if (status is not ("active" or "achieved" or "all")) status = "active";

        var cards = goals.Select(g => new SavingGoalCard
        {
            Id = g.Id,
            Title = g.Title,
            TargetAmount = g.TargetAmount,
            CurrentAmount = g.CurrentAmount ?? 0m,
            Deadline = g.Deadline?.ToDateTime(TimeOnly.MinValue),
            Color = g.Color ?? "#e11d48"
        }).ToList();

        return new SavingGoalPageViewModel
        {
            Status = status,
            Goals = cards.Where(g => status == "all" || (status == "achieved" ? g.IsAchieved : !g.IsAchieved)).ToList(),
            SourceWallets = wallets.Where(w => w.Kind != "savings").ToList(),
            TotalSaved = cards.Sum(g => g.CurrentAmount),
            TotalTarget = cards.Sum(g => g.TargetAmount),
            ActiveCount = cards.Count(g => !g.IsAchieved),
            AchievedCount = cards.Count(g => g.IsAchieved)
        };
    }

    public async Task<bool> ExistsAsync(int userId, int id, bool activeOnly = false) =>
        await _context.SavingsGoals.AnyAsync(g => g.Id == id && g.UserId == userId && (!activeOnly || !g.IsAchieved));

    public async Task<SavingGoalOperationResult> CreateAsync(int userId, SaveSavingGoalInput input)
    {
        input.Title = input.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(input.Title) || input.TargetAmount <= 0 || (input.CurrentAmount ?? 0m) < 0 || !ValidColor(input.Color))
            return SavingGoalOperationResult.Invalid;

        _context.SavingsGoals.Add(new SavingsGoal
        {
            UserId = userId, Title = input.Title, TargetAmount = input.TargetAmount,
            CurrentAmount = 0, Deadline = input.Deadline.HasValue ? DateOnly.FromDateTime(input.Deadline.Value) : null,
            Color = input.Color, IsAchieved = false, CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        return SavingGoalOperationResult.Success;
    }

    public async Task<SavingGoalOperationResult> UpdateAsync(int userId, SaveSavingGoalInput input)
    {
        input.Title = input.Title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(input.Title) || input.TargetAmount <= 0 || !ValidColor(input.Color))
            return SavingGoalOperationResult.Invalid;

        var goal = await _context.SavingsGoals.FirstOrDefaultAsync(g => g.Id == input.Id && g.UserId == userId);
        if (goal == null) return SavingGoalOperationResult.NotFound;
        goal.Title = input.Title;
        goal.TargetAmount = input.TargetAmount;
        goal.Deadline = input.Deadline.HasValue ? DateOnly.FromDateTime(input.Deadline.Value) : null;
        goal.Color = input.Color;
        goal.IsAchieved = (goal.CurrentAmount ?? 0) >= goal.TargetAmount;
        await _context.SaveChangesAsync();
        return SavingGoalOperationResult.Success;
    }

    public async Task<SavingGoalOperationResult> DeleteAsync(int userId, int id)
    {
        var goal = await _context.SavingsGoals.FirstOrDefaultAsync(g => g.Id == id && g.UserId == userId);
        if (goal == null) return SavingGoalOperationResult.NotFound;
        if ((goal.CurrentAmount ?? 0) > 0 ||
            await _context.Transactions.AnyAsync(t => t.UserId == userId && t.SavingsGoalId == goal.Id))
            return SavingGoalOperationResult.HasContributions;
        _context.SavingsGoals.Remove(goal);
        await _context.SaveChangesAsync();
        return SavingGoalOperationResult.Success;
    }

    public async Task<SavingGoalOperationResult> ContributeAsync(int userId, ContributeInput input, DateOnly date)
    {
        if (input.Amount <= 0) return SavingGoalOperationResult.Invalid;
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var goal = await _context.SavingsGoals.FirstOrDefaultAsync(g =>
            g.Id == input.GoalId && g.UserId == userId && !g.IsAchieved);
        if (goal == null) return SavingGoalOperationResult.NotFound;
        var wallet = await _context.Wallets.FirstOrDefaultAsync(w =>
            w.Id == input.WalletId && w.UserId == userId && w.IsActive && w.WalletType.ToLower() != "savings");
        if (wallet == null) return SavingGoalOperationResult.Invalid;
        if (wallet.InitialBalance < input.Amount) return SavingGoalOperationResult.InsufficientBalance;

        wallet.InitialBalance -= input.Amount;
        goal.CurrentAmount = (goal.CurrentAmount ?? 0) + input.Amount;
        goal.IsAchieved = goal.CurrentAmount >= goal.TargetAmount;
        var note = "Đóng góp: " + goal.Title;
        _context.Transactions.Add(new Transaction
        {
            UserId = userId,
            WalletId = wallet.Id,
            SavingsGoalId = goal.Id,
            TransactionType = "Expense",
            Amount = input.Amount,
            TransactionDate = date,
            Note = note.Length > 255 ? "Đóng góp mục tiêu #" + goal.Id : note,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        if (goal.IsAchieved) await _achievements.EvaluateAsync(userId);
        return SavingGoalOperationResult.Success;
    }

    private static bool ValidColor(string? color) =>
        color is { Length: 7 } && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit);
}
