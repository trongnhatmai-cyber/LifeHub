using System.Data;
using LifeHub.DataAccessLayer;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.ViewModels.FinanceModules;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.FinanceManagement;

public enum WalletOperationResult { Success, NotFound, Invalid, InsufficientBalance, HasActivity }

public sealed class WalletService
{
    private readonly ApplicationDbContext _context;

    public WalletService(ApplicationDbContext context) => _context = context;

    public async Task<WalletPageViewModel> GetPageAsync(int userId, DateOnly monthStart)
    {
        var wallets = await _context.Wallets.AsNoTracking().Where(w => w.UserId == userId)
            .OrderBy(w => w.Name).ToListAsync();
        var ids = wallets.Select(w => w.Id).ToArray();
        var transactions = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && ids.Contains(t.WalletId) && t.TransactionDate >= monthStart)
            .OrderByDescending(t => t.TransactionDate).Take(100).ToListAsync();
        var categories = await _context.Categories.AsNoTracking()
            .Where(c => c.UserId == null || c.UserId == userId).ToDictionaryAsync(c => c.Id);

        return new WalletPageViewModel
        {
            Wallets = wallets.Select(wallet => new WalletCard
            {
                Id = wallet.Id,
                Name = wallet.Name,
                Kind = wallet.WalletType.ToLowerInvariant(),
                Color = wallet.Color ?? "#e11d48",
                Balance = wallet.InitialBalance,
                MonthIncome = transactions.Where(t => t.WalletId == wallet.Id && t.TransactionType == "Income").Sum(t => t.Amount),
                MonthExpense = transactions.Where(t => t.WalletId == wallet.Id && t.TransactionType == "Expense").Sum(t => t.Amount),
                Recent = transactions.Where(t => t.WalletId == wallet.Id).Take(5).Select(t => new TransactionRow
                {
                    Id = t.Id,
                    Date = t.TransactionDate.ToDateTime(TimeOnly.MinValue),
                    Name = t.Note ?? "Giao dịch",
                    Type = t.TransactionType.ToLowerInvariant(),
                    CategoryId = t.CategoryId ?? 0,
                    CategoryName = t.CategoryId.HasValue && categories.TryGetValue(t.CategoryId.Value, out var category)
                        ? category.Name : "Chuyển tiền",
                    CategoryColor = t.CategoryId.HasValue && categories.TryGetValue(t.CategoryId.Value, out var colorCategory)
                        ? colorCategory.Color ?? "#e98ba5" : "#e98ba5",
                    WalletId = wallet.Id,
                    WalletName = wallet.Name,
                    Amount = t.Amount
                }).ToList()
            }).ToList()
        };
    }

    public async Task<bool> ExistsAsync(int userId, int id) =>
        await _context.Wallets.AnyAsync(w => w.Id == id && w.UserId == userId);

    public async Task<bool> CreateAsync(int userId, SaveWalletInput input)
    {
        input.Name = input.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(input.Name) || !AllowedKind(input.Kind) ||
            (input.OpeningBalance ?? 0m) < 0)
            return false;

        _context.Wallets.Add(new Wallet
        {
            UserId = userId,
            Name = input.Name,
            WalletType = input.Kind,
            Currency = "VND",
            Color = ValidColor(input.Color) ? input.Color : "#e11d48",
            InitialBalance = input.OpeningBalance ?? 0m,
            IsActive = true,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<WalletOperationResult> UpdateAsync(int userId, SaveWalletInput input)
    {
        input.Name = input.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(input.Name) || !AllowedKind(input.Kind) || !ValidColor(input.Color))
            return WalletOperationResult.Invalid;

        var wallet = await _context.Wallets.FirstOrDefaultAsync(w => w.Id == input.Id && w.UserId == userId);
        if (wallet == null) return WalletOperationResult.NotFound;
        wallet.Name = input.Name;
        wallet.WalletType = input.Kind;
        wallet.Color = input.Color;
        await _context.SaveChangesAsync();
        return WalletOperationResult.Success;
    }

    public async Task<WalletOperationResult> DeleteAsync(int userId, int id)
    {
        var wallet = await _context.Wallets.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId);
        if (wallet == null) return WalletOperationResult.NotFound;
        if (wallet.InitialBalance != 0 ||
            await _context.Transactions.AnyAsync(t => t.UserId == userId && (t.WalletId == id || t.ToWalletId == id)))
            return WalletOperationResult.HasActivity;

        _context.Wallets.Remove(wallet);
        await _context.SaveChangesAsync();
        return WalletOperationResult.Success;
    }

    public async Task<WalletOperationResult> TransferAsync(int userId, TransferInput input, DateOnly date)
    {
        if (input.Amount <= 0 || input.FromWalletId == input.ToWalletId)
            return WalletOperationResult.Invalid;

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var wallets = await _context.Wallets
            .Where(w => w.UserId == userId && w.IsActive &&
                        (w.Id == input.FromWalletId || w.Id == input.ToWalletId))
            .OrderBy(w => w.Id).ToListAsync();
        var source = wallets.FirstOrDefault(w => w.Id == input.FromWalletId);
        var target = wallets.FirstOrDefault(w => w.Id == input.ToWalletId);
        if (source == null || target == null || source.Currency != target.Currency)
            return WalletOperationResult.Invalid;
        if (source.InitialBalance < input.Amount)
            return WalletOperationResult.InsufficientBalance;

        source.InitialBalance -= input.Amount;
        target.InitialBalance += input.Amount;
        _context.Transactions.Add(new Transaction
        {
            UserId = userId,
            WalletId = source.Id,
            ToWalletId = target.Id,
            TransactionType = "Transfer",
            Amount = input.Amount,
            TransactionDate = date,
            Note = input.Note?.Trim(),
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return WalletOperationResult.Success;
    }

    private static bool AllowedKind(string? kind) => kind is "cash" or "bank" or "ewallet" or "savings";
    private static bool ValidColor(string? color) =>
        color is { Length: 7 } && color[0] == '#' && color.Skip(1).All(Uri.IsHexDigit);
}
