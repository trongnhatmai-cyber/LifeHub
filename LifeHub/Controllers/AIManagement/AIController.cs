using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LifeHub.BusinessLogicLayer.AI;
using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Models.AIManagement;
using LifeHub.Models.ViewModels.AIManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    [Authorize]
    [AutoValidateAntiforgeryToken]
    public class AIController : Controller
    {
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> PendingReplyLocks = new();
        private readonly ApplicationDbContext _context;
        private readonly IAiChatService _aiChatService;
        private readonly IMarkdownRenderer _markdownRenderer;

        public AIController(
            ApplicationDbContext context,
            IAiChatService aiChatService,
            IMarkdownRenderer markdownRenderer)
        {
            _context = context;
            _aiChatService = aiChatService;
            _markdownRenderer = markdownRenderer;
        }

        // GET: /AI
        [HttpGet]
        public async Task<IActionResult> Index(int? id = null, string? q = null, bool tooManyRequests = false)
        {
            ViewData["Title"] = "Trợ lý AI";
            ViewData["ActivePage"] = "AI";

            if (tooManyRequests)
            {
                TempData["ErrorMessage"] = "Bạn đang gửi yêu cầu quá nhanh. Vui lòng đợi một phút rồi thử lại.";
            }

            var model = await BuildOverviewModelAsync(User.GetUserId(), id, q);
            model.DraftMessage = TempData["DraftMessage"] as string ?? model.DraftMessage;
            if (TempData["PausePendingAi"] is true || tooManyRequests)
            {
                model.HasPendingAiReply = false;
            }
            return View("~/Views/AI/Index.cshtml", model);
        }

        // POST: /AI/CreateConversation
        [HttpPost]
        [EnableRateLimiting("ai-requests")]
        public async Task<IActionResult> CreateConversation(CreateConversationInput input)
        {
            var userId = User.GetUserId();
            var title = input.Title?.Trim();
            var prompt = input.InitialPrompt?.Trim();

            if (!ModelState.IsValid)
            {
                var firstErr = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage
                    ?? "Thông tin tạo cuộc trò chuyện chưa hợp lệ.";
                TempData["ErrorMessage"] = firstErr;
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(title))
            {
                title = !string.IsNullOrWhiteSpace(prompt)
                    ? BuildAutoTitle(prompt)
                    : $"Kế hoạch ngày {DateTime.Now:dd/MM}";
            }

            var now = DateTime.Now;
            var conv = new AiConversation
            {
                UserId = userId,
                Title = title,
                CreatedAt = now
            };

            _context.AiConversations.Add(conv);
            await _context.SaveChangesAsync();

            if (!string.IsNullOrWhiteSpace(prompt))
            {
                var userMessage = new AiMessage
                {
                    ConversationId = conv.Id,
                    Role = "user",
                    Content = prompt,
                    CreatedAt = now
                };
                _context.AiMessages.Add(userMessage);
                await _context.SaveChangesAsync();

                try
                {
                    await ProcessPendingUserMessageAsync(userId, conv.Id, userMessage.Id);
                }
                catch (TaskCanceledException)
                {
                    TempData["PausePendingAi"] = true;
                    TempData["ErrorMessage"] = "AI phản hồi quá lâu. Hãy thử lại với câu hỏi ngắn hơn hoặc kiểm tra Ollama.";
                    return RedirectToAction(nameof(Index), new { id = conv.Id });
                }
                catch (HttpRequestException)
                {
                    TempData["PausePendingAi"] = true;
                    TempData["ErrorMessage"] = "Không kết nối được với Ollama (http://localhost:11434). Prompt đã lưu và sẽ thử lại khi mở hội thoại.";
                    return RedirectToAction(nameof(Index), new { id = conv.Id });
                }
            }
            else
            {
                _context.AiMessages.Add(new AiMessage
                {
                    ConversationId = conv.Id,
                    Role = "assistant",
                    Content = "Xin chào! Mình là Trợ lý LifeHub AI. Bạn có thể hỏi mình về công việc ưu tiên hôm nay, lịch học & bài tập sắp đến hạn, tình hình thu chi trong tháng hoặc nhờ mình gợi ý lịch tập trung Pomodoro nhé.",
                    CreatedAt = now
                });
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã tạo cuộc trò chuyện mới.";
            return RedirectToAction(nameof(Index), new { id = conv.Id });
        }

        // POST: /AI/SendMessage
        [HttpPost]
        [EnableRateLimiting("ai-requests")]
        public async Task<IActionResult> SendMessage(SendMessageInput input)
        {
            var userId = User.GetUserId();
            var content = input.Content?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(content))
            {
                ModelState.AddModelError(nameof(input.Content), "Vui lòng nhập nội dung câu hỏi cho Trợ lý AI.");
            }

            if (!ModelState.IsValid)
            {
                ViewData["Title"] = "Trợ lý AI";
                ViewData["ActivePage"] = "AI";
                var invalidModel = await BuildOverviewModelAsync(userId, input.ConversationId, null);
                invalidModel.DraftMessage = input.Content ?? string.Empty;
                return View("~/Views/AI/Index.cshtml", invalidModel);
            }

            AiConversation? conv = null;
            if (input.ConversationId.HasValue && input.ConversationId.Value > 0)
            {
                conv = await _context.AiConversations
                    .FirstOrDefaultAsync(c => c.Id == input.ConversationId.Value && c.UserId == userId);
            }

            if (conv == null)
            {
                conv = new AiConversation
                {
                    UserId = userId,
                    Title = BuildAutoTitle(content),
                    CreatedAt = DateTime.Now
                };
                _context.AiConversations.Add(conv);
                await _context.SaveChangesAsync();
            }

            var userMsg = new AiMessage
            {
                ConversationId = conv.Id,
                Role = "user",
                Content = content,
                CreatedAt = DateTime.Now
            };
            _context.AiMessages.Add(userMsg);
            await _context.SaveChangesAsync();

            try
            {
                await ProcessPendingUserMessageAsync(userId, conv.Id, userMsg.Id);
            }
            catch (TaskCanceledException)
            {
                TempData["PausePendingAi"] = true;
                TempData["ErrorMessage"] = "AI phản hồi quá lâu. Hãy thử lại với câu hỏi ngắn hơn hoặc kiểm tra Ollama.";
                return RedirectToAction(nameof(Index), new { id = conv.Id });
            }
            catch (HttpRequestException)
            {
                TempData["PausePendingAi"] = true;
                TempData["ErrorMessage"] = "Không kết nối được với Ollama (http://localhost:11434). Prompt đã lưu và sẽ thử lại khi mở hội thoại.";
            }
            return RedirectToAction(nameof(Index), new { id = conv.Id });
        }

        // POST: /AI/ResumePending
        [HttpPost]
        public async Task<IActionResult> ResumePending(int conversationId)
        {
            var userId = User.GetUserId();
            var conversationExists = await _context.AiConversations
                .AnyAsync(c => c.Id == conversationId && c.UserId == userId);

            if (!conversationExists)
            {
                TempData["ErrorMessage"] = "Không tìm thấy cuộc trò chuyện cần tiếp tục.";
                return RedirectToAction(nameof(Index));
            }

            var latestMessage = await _context.AiMessages
                .Where(m => m.ConversationId == conversationId)
                .OrderByDescending(m => m.Id)
                .FirstOrDefaultAsync();

            if (latestMessage?.Role == "user")
            {
                try
                {
                    await ProcessPendingUserMessageAsync(userId, conversationId, latestMessage.Id);
                }
                catch (TaskCanceledException)
                {
                    TempData["PausePendingAi"] = true;
                    TempData["ErrorMessage"] = "AI phản hồi quá lâu. Prompt vẫn được lưu; bạn có thể mở lại hội thoại để thử tiếp.";
                }
                catch (HttpRequestException)
                {
                    TempData["PausePendingAi"] = true;
                    TempData["ErrorMessage"] = "Không kết nối được với Ollama (http://localhost:11434). Prompt vẫn được lưu; hãy bật Ollama rồi tải lại hội thoại.";
                }
            }

            return RedirectToAction(nameof(Index), new { id = conversationId });
        }

        // POST: /AI/RenameConversation
        [HttpPost]
        public async Task<IActionResult> RenameConversation(RenameConversationInput input)
        {
            var userId = User.GetUserId();
            var newTitle = input.Title?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(newTitle))
            {
                ModelState.AddModelError(nameof(input.Title), "Vui lòng nhập tiêu đề cuộc trò chuyện.");
            }

            if (!ModelState.IsValid)
            {
                var err = ModelState.Values.SelectMany(v => v.Errors).FirstOrDefault()?.ErrorMessage
                    ?? "Tiêu đề cuộc trò chuyện không hợp lệ.";
                TempData["ErrorMessage"] = err;
                return RedirectToAction(nameof(Index), new { id = input.Id });
            }

            var conv = await _context.AiConversations
                .FirstOrDefaultAsync(c => c.Id == input.Id && c.UserId == userId);

            if (conv == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy cuộc trò chuyện cần đổi tên.";
                return RedirectToAction(nameof(Index));
            }

            conv.Title = newTitle;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã cập nhật tên cuộc trò chuyện.";
            return RedirectToAction(nameof(Index), new { id = conv.Id });
        }

        // POST: /AI/DeleteConversation
        [HttpPost]
        public async Task<IActionResult> DeleteConversation(DeleteConversationInput input)
        {
            var userId = User.GetUserId();
            var conv = await _context.AiConversations
                .FirstOrDefaultAsync(c => c.Id == input.Id && c.UserId == userId);

            if (conv == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy cuộc trò chuyện cần xóa.";
                return RedirectToAction(nameof(Index));
            }

            var messages = await _context.AiMessages
                .Where(m => m.ConversationId == conv.Id)
                .ToListAsync();

            if (messages.Count > 0)
            {
                _context.AiMessages.RemoveRange(messages);
            }

            _context.AiConversations.Remove(conv);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã xóa cuộc trò chuyện.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /AI/ClearMessages
        [HttpPost]
        public async Task<IActionResult> ClearMessages(int id)
        {
            var userId = User.GetUserId();
            var conv = await _context.AiConversations
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

            if (conv == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy cuộc trò chuyện cần làm mới.";
                return RedirectToAction(nameof(Index));
            }

            var messages = await _context.AiMessages
                .Where(m => m.ConversationId == id)
                .ToListAsync();

            if (messages.Count > 0)
            {
                _context.AiMessages.RemoveRange(messages);
                await _context.SaveChangesAsync();
            }

            TempData["SuccessMessage"] = "Đã làm mới nội dung cuộc trò chuyện.";
            return RedirectToAction(nameof(Index), new { id });
        }

        // =====================================================================
        // Dựng ViewModel & Phân tích dữ liệu cá nhân để phản hồi thông minh
        // =====================================================================
        private async Task<AIOverviewViewModel> BuildOverviewModelAsync(int userId, int? activeId, string? searchQuery)
        {
            var today = DateTime.Today;
            var todayDate = DateOnly.FromDateTime(today);
            var monthStart = new DateOnly(today.Year, today.Month, 1);

            // 1. Tải toàn bộ cuộc hội thoại của người dùng
            var allConvs = await _context.AiConversations.AsNoTracking()
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            var allConvIds = allConvs.Select(c => c.Id).ToArray();
            var allMessages = allConvIds.Length == 0
                ? new List<AiMessage>()
                : await _context.AiMessages.AsNoTracking()
                    .Where(m => allConvIds.Contains(m.ConversationId))
                    .OrderBy(m => m.CreatedAt)
                    .ThenBy(m => m.Id)
                    .ToListAsync();

            var msgByConv = allMessages
                .GroupBy(m => m.ConversationId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var convItems = allConvs.Select(c =>
            {
                msgByConv.TryGetValue(c.Id, out var list);
                var lastMsg = list?.LastOrDefault();
                var preview = lastMsg == null
                    ? "Bấm để bắt đầu trò chuyện"
                    : Truncate(lastMsg.Content, 56);

                return new AIConversationItem
                {
                    Id = c.Id,
                    Title = string.IsNullOrWhiteSpace(c.Title) ? $"Hội thoại #{c.Id}" : c.Title!,
                    PreviewText = preview,
                    MessageCount = list?.Count ?? 0,
                    CreatedAt = c.CreatedAt,
                    LastActivityAt = lastMsg?.CreatedAt ?? c.CreatedAt
                };
            })
            .OrderByDescending(c => c.LastActivityAt)
            .ToList();

            var filteredConvs = string.IsNullOrWhiteSpace(searchQuery)
                ? convItems
                : convItems.Where(c =>
                    c.Title.Contains(searchQuery.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    c.PreviewText.Contains(searchQuery.Trim(), StringComparison.OrdinalIgnoreCase))
                  .ToList();

            var selectedConv = activeId.HasValue
                ? convItems.FirstOrDefault(c => c.Id == activeId.Value)
                : filteredConvs.FirstOrDefault() ?? convItems.FirstOrDefault();

            if (selectedConv != null)
            {
                selectedConv.IsActive = true;
            }

            var activeMessages = selectedConv != null && msgByConv.TryGetValue(selectedConv.Id, out var mList)
                ? mList.Select(m => new AIMessageItem
                {
                    Id = m.Id,
                    Role = m.Role,
                    Content = m.Content,
                    RenderedContent = string.Equals(m.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                        ? _markdownRenderer.Render(m.Content)
                        : string.Empty,
                    CreatedAt = m.CreatedAt
                }).ToList()
                : new List<AIMessageItem>();

            // 2. Thu thập bức tranh dữ liệu cá nhân thực tế
            var openTasks = await _context.Tasks.AsNoTracking()
                .Where(t => (t.UserId == userId || t.AssignedTo == userId) && t.Status != "done" && t.Status != "completed")
                .ToListAsync();

            var todayTasksCount = openTasks.Count(t => t.Deadline.HasValue && t.Deadline.Value.Date == today);
            var overdueTasksCount = openTasks.Count(t => t.Deadline.HasValue && t.Deadline.Value.Date < today);

            var courseIds = await _context.Courses.AsNoTracking()
                .Where(c => c.UserId == userId)
                .Select(c => c.Id)
                .ToArrayAsync();

            var upcomingAssignmentsCount = courseIds.Length == 0
                ? 0
                : await _context.Assignments.AsNoTracking()
                    .CountAsync(a => courseIds.Contains(a.CourseId) && !a.IsSubmitted && a.DueDate >= today);

            var activeProjectsCount = await _context.Projects.AsNoTracking()
                .CountAsync(p => (p.CreatedBy == userId || _context.ProjectMembers.Any(pm => pm.ProjectId == p.Id && pm.UserId == userId)) && p.Status != "completed");

            var activeGoalsCount = await _context.Goals.AsNoTracking()
                .CountAsync(g => g.UserId == userId && !g.IsCompleted);

            var activeHabits = await _context.Habits.AsNoTracking()
                .Where(h => h.UserId == userId && h.Active)
                .Select(h => h.Id)
                .ToArrayAsync();

            var checkedTodayCount = activeHabits.Length == 0
                ? 0
                : await _context.HabitLogs.AsNoTracking()
                    .CountAsync(l => activeHabits.Contains(l.HabitId) && l.CheckDate == todayDate && l.IsCompleted);

            var todayFocusMinutes = await _context.PomodoroSessions.AsNoTracking()
                .Where(p => p.UserId == userId && p.IsCompleted && p.StartedAt >= today)
                .SumAsync(p => (int?)p.DurationMinutes) ?? 0;

            var monthTx = await _context.Transactions.AsNoTracking()
                .Where(t => t.UserId == userId && t.TransactionDate >= monthStart && t.TransactionDate <= todayDate)
                .ToListAsync();

            var monthlyIncome = monthTx.Where(t => t.TransactionType == "Income").Sum(t => t.Amount);
            var monthlyExpense = monthTx.Where(t => t.TransactionType == "Expense").Sum(t => t.Amount);

            return new AIOverviewViewModel
            {
                TotalConversations = allConvs.Count,
                TotalMessages = allMessages.Count,
                OpenTasksCount = openTasks.Count,
                ActiveGoalsAndHabitsCount = activeGoalsCount + activeHabits.Length,
                SearchQuery = searchQuery,
                Conversations = filteredConvs,
                ActiveConversation = selectedConv,
                Messages = activeMessages,
                HasPendingAiReply = activeMessages.LastOrDefault()?.IsUser ?? false,
                ContextSnapshot = new AIContextSnapshot
                {
                    TodayTasksCount = todayTasksCount,
                    OverdueTasksCount = overdueTasksCount,
                    UpcomingAssignmentsCount = upcomingAssignmentsCount,
                    ActiveProjectsCount = activeProjectsCount,
                    ActiveGoalsCount = activeGoalsCount,
                    UncheckedHabitsTodayCount = Math.Max(0, activeHabits.Length - checkedTodayCount),
                    TodayFocusMinutes = todayFocusMinutes,
                    MonthlyIncome = monthlyIncome,
                    MonthlyExpense = monthlyExpense
                },
                SuggestedPrompts = GetSuggestedPrompts()
            };
        }

        private async Task ProcessPendingUserMessageAsync(int userId, int conversationId, int userMessageId)
        {
            var messageLock = PendingReplyLocks.GetOrAdd(userMessageId, _ => new SemaphoreSlim(1, 1));
            await messageLock.WaitAsync();

            try
            {
                var belongsToUser = await _context.AiConversations
                    .AnyAsync(c => c.Id == conversationId && c.UserId == userId);
                if (!belongsToUser)
                {
                    return;
                }

                var userMessage = await _context.AiMessages
                    .FirstOrDefaultAsync(m => m.Id == userMessageId &&
                                              m.ConversationId == conversationId &&
                                              m.Role == "user");
                if (userMessage == null)
                {
                    return;
                }

                var nextMessage = await _context.AiMessages
                    .Where(m => m.ConversationId == conversationId && m.Id > userMessageId)
                    .OrderBy(m => m.Id)
                    .FirstOrDefaultAsync();
                if (nextMessage?.Role == "assistant")
                {
                    return;
                }

                var systemPrompt = await BuildPersonalContextPromptAsync(userId);
                var history = await _context.AiMessages.AsNoTracking()
                    .Where(m => m.ConversationId == conversationId && m.Id <= userMessageId)
                    .OrderByDescending(m => m.Id)
                    .Take(12)
                    .ToListAsync();
                history.Reverse();

                var promptMessages = new List<AiChatPromptMessage>
                {
                    new("system", systemPrompt)
                };
                foreach (var msg in history)
                {
                    var role = string.Equals(msg.Role, "user", StringComparison.OrdinalIgnoreCase)
                        ? "user"
                        : "assistant";
                    promptMessages.Add(new AiChatPromptMessage(role, msg.Content));
                }

                var reply = await _aiChatService.GenerateReplyAsync(promptMessages);
                _context.AiMessages.Add(new AiMessage
                {
                    ConversationId = conversationId,
                    Role = "assistant",
                    Content = reply,
                    CreatedAt = DateTime.Now
                });
                await _context.SaveChangesAsync();
            }
            finally
            {
                messageLock.Release();
            }
        }

        private async Task<string> BuildPersonalContextPromptAsync(int userId)
        {
            var vi = new CultureInfo("vi-VN");
            var now = DateTime.Now;
            var today = now.Date;
            var todayDate = DateOnly.FromDateTime(today);
            var monthStart = new DateOnly(today.Year, today.Month, 1);
            var dayOfWeekVi = today.DayOfWeek switch
            {
                DayOfWeek.Monday => "Thứ Hai",
                DayOfWeek.Tuesday => "Thứ Ba",
                DayOfWeek.Wednesday => "Thứ Tư",
                DayOfWeek.Thursday => "Thứ Năm",
                DayOfWeek.Friday => "Thứ Sáu",
                DayOfWeek.Saturday => "Thứ Bảy",
                _ => "Chủ Nhật"
            };

            var openTasks = await _context.Tasks.AsNoTracking()
                .Where(t => (t.UserId == userId || t.AssignedTo == userId) && t.Status != "done" && t.Status != "completed")
                .OrderBy(t => t.Deadline ?? DateTime.MaxValue)
                .ToListAsync();
            var overdueTasks = openTasks.Where(t => t.Deadline.HasValue && t.Deadline.Value.Date < today).ToList();
            var todayTasks = openTasks.Where(t => t.Deadline.HasValue && t.Deadline.Value.Date == today).ToList();

            var courses = await _context.Courses.AsNoTracking()
                .Where(c => c.UserId == userId)
                .ToListAsync();
            var activeCourses = courses.Where(c => c.Status != "completed").ToList();
            var courseIds = courses.Select(c => c.Id).ToArray();
            var courseMap = courses.ToDictionary(c => c.Id, c => string.IsNullOrWhiteSpace(c.CourseCode) ? c.CourseName : $"{c.CourseCode} - {c.CourseName}");

            var todaySchedules = courseIds.Length == 0
                ? new()
                : await _context.CourseSchedules.AsNoTracking()
                    .Where(s => courseIds.Contains(s.CourseId) && s.DayOfWeek == (int)today.DayOfWeek)
                    .OrderBy(s => s.StartTime)
                    .ToListAsync();

            var pendingAssignments = courseIds.Length == 0
                ? new()
                : await _context.Assignments.AsNoTracking()
                    .Where(a => courseIds.Contains(a.CourseId) && !a.IsSubmitted)
                    .OrderBy(a => a.DueDate)
                    .Take(10)
                    .ToListAsync();

            var upcomingEvents = await _context.Events.AsNoTracking()
                .Where(e => e.UserId == userId && e.StartTime >= today && e.StartTime < today.AddDays(7))
                .OrderBy(e => e.StartTime)
                .Take(8)
                .ToListAsync();

            var activeProjects = await _context.Projects.AsNoTracking()
                .Where(p => (p.CreatedBy == userId || _context.ProjectMembers.Any(pm => pm.ProjectId == p.Id && pm.UserId == userId)) && p.Status != "completed")
                .OrderBy(p => p.DueDate ?? DateOnly.MaxValue)
                .Take(8)
                .ToListAsync();

            var activeGoals = await _context.Goals.AsNoTracking()
                .Where(g => g.UserId == userId && !g.IsCompleted)
                .OrderBy(g => g.TargetDate ?? DateOnly.MaxValue)
                .Take(8)
                .ToListAsync();

            var activeHabits = await _context.Habits.AsNoTracking()
                .Where(h => h.UserId == userId && h.Active)
                .OrderBy(h => h.Title)
                .ToListAsync();
            var habitIds = activeHabits.Select(h => h.Id).ToArray();
            var checkedTodayIds = habitIds.Length == 0
                ? new HashSet<int>()
                : (await _context.HabitLogs.AsNoTracking()
                    .Where(l => habitIds.Contains(l.HabitId) && l.CheckDate == todayDate && l.IsCompleted)
                    .Select(l => l.HabitId)
                    .ToListAsync()).ToHashSet();

            var todayFocusMinutes = await _context.PomodoroSessions.AsNoTracking()
                .Where(p => p.UserId == userId && p.IsCompleted && p.StartedAt >= today)
                .SumAsync(p => (int?)p.DurationMinutes) ?? 0;
            var weekFocusMinutes = await _context.PomodoroSessions.AsNoTracking()
                .Where(p => p.UserId == userId && p.IsCompleted && p.StartedAt >= today.AddDays(-6))
                .SumAsync(p => (int?)p.DurationMinutes) ?? 0;

            var wallets = await _context.Wallets.AsNoTracking()
                .Where(w => w.UserId == userId && w.IsActive)
                .ToListAsync();
            var allTx = await _context.Transactions.AsNoTracking()
                .Where(t => t.UserId == userId)
                .ToListAsync();
            var monthTx = allTx.Where(t => t.TransactionDate >= monthStart && t.TransactionDate <= todayDate).ToList();
            var monthlyIncome = monthTx.Where(t => t.TransactionType == "Income").Sum(t => t.Amount);
            var monthlyExpense = monthTx.Where(t => t.TransactionType == "Expense").Sum(t => t.Amount);
            decimal totalWalletBalance = wallets.Sum(w => w.InitialBalance)
                + allTx.Where(t => t.TransactionType == "Income").Sum(t => t.Amount)
                - allTx.Where(t => t.TransactionType == "Expense").Sum(t => t.Amount);

            var savingGoals = await _context.SavingsGoals.AsNoTracking()
                .Where(s => s.UserId == userId && !s.IsAchieved)
                .OrderBy(s => s.Deadline ?? DateOnly.MaxValue)
                .Take(5)
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Bạn là Trợ lý AI cá nhân của hệ thống quản lý cuộc sống LifeHub.");
            sb.AppendLine($"Thời gian hiện tại: {dayOfWeekVi}, ngày {now:dd/MM/yyyy}, lúc {now:HH:mm}.");
            sb.AppendLine("Quy tắc bắt buộc:");
            sb.AppendLine("- Trả lời bằng tiếng Việt rõ ràng, súc tích, thân thiện, trình bày Markdown gọn gàng.");
            sb.AppendLine("- Sử dụng CHÍNH XÁC ngày giờ hiện tại và dữ liệu cá nhân dưới đây; nếu mục nào ghi 'Không có' hoặc '0', hãy nói rõ người dùng chưa có dữ liệu ở mục đó, TUYỆT ĐỐI không tự bịa công việc, môn học hay số tiền.");
            sb.AppendLine();
            sb.AppendLine("=== DỮ LIỆU THỰC TẾ CỦA NGƯỜI DÙNG ===");
            sb.AppendLine($"1) Công việc đang mở: {openTasks.Count} (quá hạn: {overdueTasks.Count}, hạn hôm nay: {todayTasks.Count}).");
            if (openTasks.Count > 0)
            {
                foreach (var t in openTasks.Take(10))
                {
                    var dl = t.Deadline.HasValue ? t.Deadline.Value.ToString("dd/MM/yyyy HH:mm") : "không hạn";
                    var tag = t.Deadline.HasValue && t.Deadline.Value.Date < today ? " [QUÁ HẠN]" : t.Deadline.HasValue && t.Deadline.Value.Date == today ? " [HÔM NAY]" : "";
                    sb.AppendLine($"   - {t.Title} (ưu tiên: {t.Priority}, trạng thái: {t.Status}, hạn: {dl}){tag}");
                }
            }

            sb.AppendLine($"2) Học tập: {activeCourses.Count} môn đang học; {todaySchedules.Count} buổi học hôm nay; {pendingAssignments.Count} bài tập/kỳ thi chưa nộp.");
            foreach (var s in todaySchedules)
            {
                var cname = courseMap.GetValueOrDefault(s.CourseId, "Môn học");
                sb.AppendLine($"   - Lịch hôm nay: {cname} ({s.StartTime:hh\\:mm}-{s.EndTime:hh\\:mm}, phòng/link: {s.RoomOrLink ?? "chưa ghi"})");
            }
            foreach (var a in pendingAssignments)
            {
                var cname = courseMap.GetValueOrDefault(a.CourseId, "Môn học");
                sb.AppendLine($"   - Bài tập/thi ({a.AssignmentType}): {a.Title} [{cname}], hạn: {a.DueDate:dd/MM/yyyy HH:mm}");
            }

            sb.AppendLine($"3) Sự kiện lịch sắp tới (7 ngày): {upcomingEvents.Count} mục.");
            foreach (var ev in upcomingEvents)
            {
                sb.AppendLine($"   - {ev.Title} ({ev.StartTime:dd/MM HH:mm}, địa điểm: {ev.Location ?? "không có"})");
            }

            sb.AppendLine($"4) Dự án đang tham gia: {activeProjects.Count}.");
            foreach (var p in activeProjects)
            {
                var due = p.DueDate.HasValue ? p.DueDate.Value.ToString("dd/MM/yyyy") : "chưa đặt";
                sb.AppendLine($"   - {p.Name} ({p.Status}, tiến độ {p.ProgressPercent}%, hạn: {due})");
            }

            var uncheckedHabits = activeHabits.Where(h => !checkedTodayIds.Contains(h.Id)).ToList();
            sb.AppendLine($"5) Mục tiêu & Thói quen: {activeGoals.Count} mục tiêu đang thực hiện; {activeHabits.Count} thói quen đang bật (hôm nay đã check-in {checkedTodayIds.Count}, chưa check-in {uncheckedHabits.Count}).");
            foreach (var g in activeGoals)
            {
                var due = g.TargetDate.HasValue ? g.TargetDate.Value.ToString("dd/MM/yyyy") : "không hạn";
                sb.AppendLine($"   - Mục tiêu: {g.Title} ({g.ProgressPercent}%, hạn: {due})");
            }
            foreach (var h in uncheckedHabits)
            {
                sb.AppendLine($"   - Thói quen CHƯA check-in hôm nay: {h.Title} (chuỗi hiện tại: {h.CurrentStreak})");
            }

            sb.AppendLine($"6) Pomodoro: hôm nay tập trung {todayFocusMinutes} phút; 7 ngày qua {weekFocusMinutes} phút.");
            sb.AppendLine($"7) Tài chính tháng {today:MM/yyyy}: Thu {monthlyIncome.ToString("N0", vi)} ₫, Chi {monthlyExpense.ToString("N0", vi)} ₫, Chênh lệch {(monthlyIncome - monthlyExpense).ToString("N0", vi)} ₫; Tổng số dư ví đang bật: {totalWalletBalance.ToString("N0", vi)} ₫.");
            foreach (var sg in savingGoals)
            {
                sb.AppendLine($"   - Mục tiêu tiết kiệm: {sg.Title} ({(sg.CurrentAmount ?? 0m).ToString("N0", vi)} / {sg.TargetAmount.ToString("N0", vi)} ₫)");
            }

            return sb.ToString();
        }

        private static List<AIPromptSuggestion> GetSuggestedPrompts() => new()
        {
            new()
            {
                Category = "KẾ HOẠCH NGÀY",
                AccentColor = "#ea580c",
                Title = "Sắp xếp việc ưu tiên hôm nay",
                Prompt = "Tổng hợp các công việc cần ưu tiên và gợi ý kế hoạch làm việc hôm nay cho mình."
            },
            new()
            {
                Category = "HỌC TẬP",
                AccentColor = "#2563eb",
                Title = "Kiểm tra bài tập & kỳ thi sắp tới",
                Prompt = "Cho mình biết tiến độ học tập và các bài tập, lịch thi nào sắp đến hạn nộp?"
            },
            new()
            {
                Category = "TÀI CHÍNH",
                AccentColor = "#e11d48",
                Title = "Phân tích thu chi tháng này",
                Prompt = "Phân tích tình hình thu chi, số dư ví và tiến độ tiết kiệm tháng này của mình."
            },
            new()
            {
                Category = "MỤC TIÊU & HABIT",
                AccentColor = "#4f46e5",
                Title = "Rà soát OKR & chuỗi thói quen",
                Prompt = "Kiểm tra tiến độ mục tiêu và các thói quen nào hôm nay mình chưa check-in?"
            }
        };

        private static bool ContainsAny(string source, params string[] keywords)
        {
            foreach (var kw in keywords)
            {
                if (source.Contains(kw, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static string BuildAutoTitle(string content)
        {
            var clean = content.Replace("\r", " ").Replace("\n", " ").Trim();
            return clean.Length <= 48 ? clean : clean[..48].TrimEnd() + "…";
        }

        private static string Truncate(string text, int maxLen)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var oneLine = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return oneLine.Length <= maxLen ? oneLine : oneLine[..maxLen].TrimEnd() + "…";
        }
    }
}
