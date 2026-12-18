using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using LifeHub.BusinessLogicLayer.KnowledgeManagement;
using LifeHub.Models.FinanceManagement;
using LifeHub.Models.KnowledgeManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.AI;

public sealed partial class AiAssistantToolService
{
    private IEnumerable<AiToolDeclaration> GetFinanceAndKnowledgeToolDeclarations() => new AiToolDeclaration[]
    {
        new(
            "get_budget_status",
            "Kiểm tra tình hình ngân sách chi tiêu tháng hiện tại theo từng danh mục (hạn mức, đã chi, còn lại, cảnh báo vượt).",
            new
            {
                type = "object",
                properties = new
                {
                    month = new { type = "integer", description = "Tháng (1-12, mặc định tháng hiện tại)." },
                    year = new { type = "integer", description = "Năm (mặc định năm hiện tại)." }
                }
            }),

        new(
            "create_budget",
            "Thiết lập hoặc cập nhật hạn mức ngân sách chi tiêu tháng cho một danh mục.",
            new
            {
                type = "object",
                properties = new
                {
                    category_keyword = new { type = "string", description = "Tên danh mục chi tiêu (VD: Ăn uống, Di chuyển...)." },
                    limit_amount = new { type = "number", description = "Hạn mức ngân sách (> 0 VNĐ)." },
                    alert_threshold_percent = new { type = "integer", description = "Ngưỡng % cảnh báo chi tiêu (1-100, mặc định 80)." },
                    month = new { type = "integer", description = "Tháng (mặc định tháng hiện tại)." },
                    year = new { type = "integer", description = "Năm (mặc định năm hiện tại)." }
                },
                required = new[] { "category_keyword", "limit_amount" }
            }),

        new(
            "create_savings_goal",
            "Tạo một mục tiêu tiết kiệm tài chính mới.",
            new
            {
                type = "object",
                properties = new
                {
                    title = new { type = "string", description = "Tên mục tiêu tiết kiệm (tối đa 150 ký tự)." },
                    target_amount = new { type = "number", description = "Số tiền mục tiêu (> 0 VNĐ)." },
                    deadline = new { type = "string", description = "Hạn đạt được yyyy-MM-dd (tùy chọn)." }
                },
                required = new[] { "title", "target_amount" }
            }),

        new(
            "contribute_savings_goal",
            "Nạp/trích một khoản tiền từ ví vào mục tiêu tiết kiệm.",
            new
            {
                type = "object",
                properties = new
                {
                    savings_goal_keyword = new { type = "string", description = "Tên mục tiêu tiết kiệm." },
                    amount = new { type = "number", description = "Số tiền góp thêm (> 0 VNĐ)." },
                    wallet_keyword = new { type = "string", description = "Tên ví trích tiền (mặc định ví đầu tiên đang bật)." },
                    note = new { type = "string", description = "Ghi chú giao dịch." }
                },
                required = new[] { "savings_goal_keyword", "amount" }
            }),

        new(
            "create_wallet",
            "Tạo một ví tiền mới trong phân hệ Tài chính.",
            new
            {
                type = "object",
                properties = new
                {
                    name = new { type = "string", description = "Tên ví (VD: Ví tiền mặt, Ngân hàng MB)." },
                    initial_balance = new { type = "number", description = "Số dư ban đầu (>= 0 VNĐ)." }
                },
                required = new[] { "name" }
            }),

        new(
            "create_transaction",
            "Ghi nhận một giao dịch Thu nhập (Income) hoặc Chi tiêu (Expense) vào ví.",
            new
            {
                type = "object",
                properties = new
                {
                    transaction_type = new { type = "string", @enum = new[] { "Income", "Expense" }, description = "Income (thu) hoặc Expense (chi)." },
                    amount = new { type = "number", description = "Số tiền (> 0 VNĐ)." },
                    transaction_date = new { type = "string", description = "Ngày giao dịch yyyy-MM-dd (mặc định hôm nay)." },
                    note = new { type = "string", description = "Nội dung giao dịch." },
                    wallet_keyword = new { type = "string", description = "Tên ví (mặc định ví đầu tiên đang bật)." },
                    category_keyword = new { type = "string", description = "Tên danh mục thu/chi." }
                },
                required = new[] { "transaction_type", "amount" }
            }),

        new(
            "create_note",
            "Tạo ghi chú mới trong phân hệ Kiến thức & Tài liệu.",
            new
            {
                type = "object",
                properties = new
                {
                    title = new { type = "string", description = "Tiêu đề ghi chú." },
                    content = new { type = "string", description = "Nội dung ghi chú dạng văn bản thuần." },
                    course_keyword = new { type = "string", description = "Môn học liên kết (tùy chọn)." },
                    project_keyword = new { type = "string", description = "Dự án liên kết (tùy chọn)." },
                    is_pinned = new { type = "boolean", description = "Ghim ghi chú hay không." }
                },
                required = new[] { "title", "content" }
            }),

        new(
            "update_note",
            "Cập nhật nội dung hoặc nối thêm đoạn mới vào một ghi chú đã có.",
            new
            {
                type = "object",
                properties = new
                {
                    note_id = new { type = "integer", description = "ID ghi chú." },
                    title_keyword = new { type = "string", description = "Từ khóa tiêu đề ghi chú." },
                    append_content = new { type = "string", description = "Nội dung nối thêm vào cuối ghi chú." },
                    replace_content = new { type = "string", description = "Nội dung thay thế toàn bộ (nếu không dùng append)." },
                    is_pinned = new { type = "boolean", description = "Đặt trạng thái ghim." }
                }
            }),

        new(
            "search_notes_and_documents",
            "Tìm kiếm ghi chú và tài liệu (bao gồm tệp lưu trên Google Drive) theo từ khóa, môn học hoặc dự án.",
            new
            {
                type = "object",
                properties = new
                {
                    keyword = new { type = "string", description = "Từ khóa tên ghi chú hoặc tên tệp." },
                    course_keyword = new { type = "string", description = "Lọc theo môn học (tùy chọn)." }
                }
            })
    };

    private async Task<object> GetBudgetStatusAsync(int userId, JsonElement args)
    {
        var now = DateTime.Today;
        var month = Math.Clamp(GetInt(args, "month") ?? now.Month, 1, 12);
        var year = Math.Clamp(GetInt(args, "year") ?? now.Year, 2000, 2100);
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);

        var budgets = await (from b in _context.Budgets.AsNoTracking()
                             join c in _context.Categories.AsNoTracking() on b.CategoryId equals c.Id
                             where b.UserId == userId && b.Month == month && b.Year == year
                             select new { b.Id, b.CategoryId, CategoryName = c.Name, b.LimitAmount, b.AlertThresholdPercent })
            .ToListAsync();

        var expenses = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.TransactionType == "Expense" &&
                        t.TransactionDate >= start && t.TransactionDate <= end && t.CategoryId.HasValue)
            .GroupBy(t => t.CategoryId!.Value)
            .ToDictionaryAsync(g => g.Key, g => g.Sum(t => t.Amount));

        var items = budgets.Select(b =>
        {
            var spent = expenses.GetValueOrDefault(b.CategoryId, 0m);
            var pct = b.LimitAmount > 0 ? Math.Round((double)(spent / b.LimitAmount * 100m), 1) : 0;
            var threshold = b.AlertThresholdPercent ?? 80;
            return new
            {
                b.CategoryName,
                LimitAmount = b.LimitAmount,
                SpentAmount = spent,
                RemainingAmount = b.LimitAmount - spent,
                UsedPercent = pct,
                Status = spent > b.LimitAmount ? "Đã vượt ngân sách" : pct >= threshold ? "Sắp đạt ngưỡng" : "Trong hạn mức"
            };
        }).ToList();

        return Ok(new { month, year, budgets = items, url = "/Finance" });
    }

    private async Task<object> CreateBudgetAsync(int userId, JsonElement args)
    {
        var catKw = (GetString(args, "category_keyword") ?? string.Empty).Trim();
        var limit = GetDecimal(args, "limit_amount") ?? 0m;
        if (limit <= 0) return Fail("Hạn mức ngân sách phải lớn hơn 0.");

        var cats = await _context.Categories.AsNoTracking()
            .Where(c => (c.UserId == null || c.UserId == userId) && c.Type == "Expense")
            .ToListAsync();
        var cat = cats.FirstOrDefault(c => c.Name.Contains(catKw, StringComparison.OrdinalIgnoreCase));
        if (cat == null)
            return Fail($"Không tìm thấy danh mục chi tiêu '{catKw}'. Hãy nêu đúng tên danh mục (VD: Ăn uống, Di chuyển...).");

        var now = DateTime.Today;
        var month = Math.Clamp(GetInt(args, "month") ?? now.Month, 1, 12);
        var year = Math.Clamp(GetInt(args, "year") ?? now.Year, 2000, 2100);
        var threshold = GetInt(args, "alert_threshold_percent");
        var safeThreshold = threshold.HasValue ? Math.Clamp(threshold.Value, 1, 100) : 80;

        var existing = await _context.Budgets.FirstOrDefaultAsync(b =>
            b.UserId == userId && b.CategoryId == cat.Id && b.Month == month && b.Year == year);
        if (existing != null)
        {
            existing.LimitAmount = limit;
            if (threshold.HasValue) existing.AlertThresholdPercent = safeThreshold;
        }
        else
        {
            existing = new Budget
            {
                UserId = userId,
                CategoryId = cat.Id,
                LimitAmount = limit,
                Month = month,
                Year = year,
                AlertThresholdPercent = safeThreshold
            };
            _context.Budgets.Add(existing);
        }
        await _context.SaveChangesAsync();

        return Ok(new { budgetId = existing.Id, category = cat.Name, limitAmount = limit, month, year, url = "/Finance" });
    }

    private async Task<object> CreateSavingsGoalAsync(int userId, JsonElement args)
    {
        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (title.Length is < 1 or > 150) return Fail("Tên mục tiêu tiết kiệm phải từ 1 đến 150 ký tự.");
        var target = GetDecimal(args, "target_amount") ?? 0m;
        if (target <= 0) return Fail("Số tiền mục tiêu phải lớn hơn 0.");

        DateOnly? deadline = null;
        var dlRaw = GetString(args, "deadline");
        if (!string.IsNullOrWhiteSpace(dlRaw))
        {
            if (!TryParseDate(dlRaw, out var parsed)) return Fail("Hạn mục tiêu không hợp lệ (cần yyyy-MM-dd).");
            deadline = parsed;
        }

        var sg = new SavingsGoal
        {
            UserId = userId,
            Title = title,
            TargetAmount = target,
            CurrentAmount = 0,
            Deadline = deadline,
            IsAchieved = false,
            Color = "#0ea5e9",
            CreatedAt = DateTime.Now
        };
        _context.SavingsGoals.Add(sg);
        await _context.SaveChangesAsync();

        return Ok(new
        {
            savingsGoalId = sg.Id,
            title = sg.Title,
            targetAmount = sg.TargetAmount,
            deadline = sg.Deadline?.ToString("dd/MM/yyyy"),
            url = "/SavingGoal"
        });
    }

    private async Task<object> ContributeSavingsGoalAsync(int userId, JsonElement args)
    {
        var sgKw = (GetString(args, "savings_goal_keyword") ?? string.Empty).Trim();
        var amount = GetDecimal(args, "amount") ?? 0m;
        if (amount <= 0) return Fail("Số tiền góp vào tiết kiệm phải lớn hơn 0.");

        var goals = await _context.SavingsGoals.AsNoTracking()
            .Where(s => s.UserId == userId && !s.IsAchieved)
            .ToListAsync();
        var sg = goals.FirstOrDefault(s => s.Title.Contains(sgKw, StringComparison.OrdinalIgnoreCase));
        if (sg == null) return Fail($"Không tìm thấy mục tiêu tiết kiệm đang mở khớp với '{sgKw}'.");

        var wallet = await ResolveWalletAsync(userId, GetString(args, "wallet_keyword"));
        if (wallet == null) return Fail("Bạn chưa có ví tiền nào đang bật.");

        var created = await _transactionService.CreateAsync(
            userId, "Expense", wallet.Id, null, null, sg.Id,
            amount, DateOnly.FromDateTime(DateTime.Today),
            GetString(args, "note") ?? $"Góp vào tiết kiệm: {sg.Title}");
        if (created == null)
        {
            return wallet.InitialBalance < amount
                ? Fail($"Số dư ví \"{wallet.Name}\" ({wallet.InitialBalance:N0} ₫) không đủ để trích {amount:N0} ₫.")
                : Fail("Không thể thực hiện giao dịch góp tiết kiệm.");
        }

        return Ok(new
        {
            transactionId = created.Id,
            savingsGoal = sg.Title,
            amount,
            wallet = wallet.Name,
            url = "/SavingGoal"
        });
    }

    private async Task<object> CreateWalletAsync(int userId, JsonElement args)
    {
        var name = (GetString(args, "name") ?? string.Empty).Trim();
        if (name.Length is < 1 or > 100) return Fail("Tên ví phải từ 1 đến 100 ký tự.");
        var balance = GetDecimal(args, "initial_balance") ?? 0m;
        if (balance < 0) return Fail("Số dư ban đầu không được âm.");

        var wallet = new Wallet
        {
            UserId = userId,
            Name = name,
            InitialBalance = balance,
            IsActive = true,
            CreatedAt = DateTime.Now
        };
        _context.Wallets.Add(wallet);
        await _context.SaveChangesAsync();

        return Ok(new { walletId = wallet.Id, name = wallet.Name, initialBalance = wallet.InitialBalance, url = "/Wallet" });
    }

    private async Task<object> CreateTransactionAsync(int userId, JsonElement args)
    {
        var typeRaw = (GetString(args, "transaction_type") ?? "").Trim();
        var type = typeRaw.Equals("Income", StringComparison.OrdinalIgnoreCase) ? "Income"
            : typeRaw.Equals("Expense", StringComparison.OrdinalIgnoreCase) ? "Expense"
            : string.Empty;
        if (string.IsNullOrEmpty(type))
            return Fail("Loại giao dịch phải là Income (Thu) hoặc Expense (Chi).");

        var amount = GetDecimal(args, "amount") ?? 0m;
        if (amount <= 0) return Fail("Số tiền giao dịch phải lớn hơn 0.");

        var date = DateOnly.FromDateTime(DateTime.Today);
        var dateRaw = GetString(args, "transaction_date");
        if (!string.IsNullOrWhiteSpace(dateRaw) && !TryParseDate(dateRaw, out date))
            return Fail("Ngày giao dịch không hợp lệ (cần yyyy-MM-dd).");

        var wallet = await ResolveWalletAsync(userId, GetString(args, "wallet_keyword"));
        if (wallet == null) return Fail("Bạn chưa có ví tiền nào đang bật trong phân hệ Tài chính.");

        int? categoryId = null;
        var catKeyword = GetString(args, "category_keyword")?.Trim();
        if (!string.IsNullOrWhiteSpace(catKeyword))
        {
            var cats = await _context.Categories.AsNoTracking()
                .Where(c => (c.UserId == null || c.UserId == userId) && c.Type == type)
                .ToListAsync();
            categoryId = cats.FirstOrDefault(c => c.Name.Contains(catKeyword, StringComparison.OrdinalIgnoreCase))?.Id;
        }

        var created = await _transactionService.CreateAsync(
            userId, type, wallet.Id, null, categoryId, null, amount, date, GetString(args, "note"));
        if (created == null)
        {
            return type == "Expense" && wallet.InitialBalance < amount
                ? Fail($"Số dư ví \"{wallet.Name}\" ({wallet.InitialBalance:N0} ₫) không đủ để ghi nhận khoản chi {amount:N0} ₫.")
                : Fail("Không thể ghi nhận giao dịch.");
        }

        return Ok(new
        {
            transactionId = created.Id,
            type = created.TransactionType,
            amount = created.Amount,
            wallet = wallet.Name,
            date = created.TransactionDate.ToString("dd/MM/yyyy"),
            url = "/Transaction"
        });
    }

    private async Task<Wallet?> ResolveWalletAsync(int userId, string? keyword)
    {
        var wallets = await _context.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId && w.IsActive)
            .OrderBy(w => w.Id)
            .ToListAsync();
        if (wallets.Count == 0) return null;
        if (string.IsNullOrWhiteSpace(keyword)) return wallets[0];
        return wallets.FirstOrDefault(w => w.Name.Contains(keyword.Trim(), StringComparison.OrdinalIgnoreCase)) ?? wallets[0];
    }

    private async Task<object> CreateNoteAsync(int userId, JsonElement args)
    {
        var title = (GetString(args, "title") ?? string.Empty).Trim();
        var body = (GetString(args, "content") ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Fail("Tiêu đề ghi chú phải từ 1 đến 200 ký tự.");
        if (string.IsNullOrWhiteSpace(body))
            return Fail("Vui lòng cung cấp nội dung ghi chú.");

        var htmlParagraphs = PlainTextToHtml(body);
        var courseId = await FindCourseIdAsync(userId, GetString(args, "course_keyword"));
        var projectId = await FindVisibleProjectIdAsync(userId, GetString(args, "project_keyword"));
        var note = new Note
        {
            UserId = userId,
            CourseId = courseId,
            ProjectId = projectId,
            Title = title,
            Content = htmlParagraphs,
            IsPinned = GetBool(args, "is_pinned") ?? false,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };
        _context.Notes.Add(note);
        await _context.SaveChangesAsync();

        return Ok(new { noteId = note.Id, title = note.Title, url = $"/Knowledge/Editor/{note.Id}" });
    }

    private async Task<object> UpdateNoteAsync(int userId, JsonElement args)
    {
        var noteId = GetInt(args, "note_id");
        var kw = GetString(args, "title_keyword")?.Trim();
        Note? note = null;
        if (noteId.HasValue && noteId.Value > 0)
            note = await _context.Notes.FirstOrDefaultAsync(n => n.Id == noteId.Value && n.UserId == userId);
        else if (!string.IsNullOrWhiteSpace(kw))
        {
            var list = await _context.Notes.Where(n => n.UserId == userId).OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt).ToListAsync();
            note = list.FirstOrDefault(n => n.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        if (note == null) return Fail("Không tìm thấy ghi chú thuộc tài khoản của bạn.");

        var append = GetString(args, "append_content")?.Trim();
        var replace = GetString(args, "replace_content")?.Trim();
        if (!string.IsNullOrWhiteSpace(append))
            note.Content = (note.Content ?? string.Empty) + PlainTextToHtml(append);
        else if (!string.IsNullOrWhiteSpace(replace))
            note.Content = PlainTextToHtml(replace);

        var pin = GetBool(args, "is_pinned");
        if (pin.HasValue) note.IsPinned = pin.Value;

        note.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();

        return Ok(new { noteId = note.Id, title = note.Title, isPinned = note.IsPinned, url = $"/Knowledge/Editor/{note.Id}" });
    }

    private async Task<object> SearchNotesAndDocumentsAsync(int userId, JsonElement args)
    {
        var kw = (GetString(args, "keyword") ?? string.Empty).Trim();
        var courseId = await FindCourseIdAsync(userId, GetString(args, "course_keyword"));

        var notesQuery = _context.Notes.AsNoTracking().Where(n => n.UserId == userId);
        if (courseId.HasValue) notesQuery = notesQuery.Where(n => n.CourseId == courseId);
        var notesList = await notesQuery.OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt).Take(40).ToListAsync();
        if (!string.IsNullOrWhiteSpace(kw))
            notesList = notesList.Where(n => n.Title.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();

        var docsQuery = _context.Documents.AsNoTracking().Where(d => d.UserId == userId);
        if (courseId.HasValue) docsQuery = docsQuery.Where(d => d.CourseId == courseId);
        var docsList = await docsQuery.OrderByDescending(d => d.UploadedAt).Take(40).ToListAsync();
        if (!string.IsNullOrWhiteSpace(kw))
            docsList = docsList.Where(d => d.FileName.Contains(kw, StringComparison.OrdinalIgnoreCase)).ToList();

        return Ok(new
        {
            notes = notesList.Take(10).Select(n => new
            {
                n.Id,
                n.Title,
                n.IsPinned,
                UpdatedAt = (n.UpdatedAt ?? n.CreatedAt).ToString("dd/MM/yyyy"),
                url = $"/Knowledge/Editor/{n.Id}"
            }).ToList(),
            documents = docsList.Take(10).Select(d => new
            {
                d.Id,
                d.FileName,
                d.FileType,
                SizeKb = d.FileSizeKb,
                IsOnGoogleDrive = d.FilePath.StartsWith("drive:", StringComparison.Ordinal),
                DriveUrl = d.FilePath.StartsWith("drive:", StringComparison.Ordinal)
                    ? GoogleDriveService.BuildDriveViewUrl(d.FilePath[6..])
                    : null,
                AppUrl = d.CourseId.HasValue && d.FilePath.StartsWith("drive:", StringComparison.Ordinal)
                    ? $"/Study/OpenDocument/{d.Id}"
                    : d.FilePath.StartsWith("drive:", StringComparison.Ordinal)
                        ? $"/Knowledge/Download/{d.Id}"
                        : d.FilePath
            }).ToList()
        });
    }

    private static string PlainTextToHtml(string body) =>
        string.Join("",
            body.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => $"<p>{WebUtility.HtmlEncode(line.Trim())}</p>"));
}
