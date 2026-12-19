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
using LifeHub.Models.ViewModels.TaskManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LifeHub.Controllers
{
    [Authorize]
    [AutoValidateAntiforgeryToken]
    public class AIController : Controller
    {
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> PendingReplyLocks = new();
        private readonly ApplicationDbContext _context;
        private readonly IAiChatService _aiChatService;
        private readonly AiAssistantToolService _toolService;
        private readonly IMarkdownRenderer _markdownRenderer;
        private readonly IOptionsMonitor<GeminiOptions> _geminiOptions;

        public AIController(
            ApplicationDbContext context,
            IAiChatService aiChatService,
            AiAssistantToolService toolService,
            IMarkdownRenderer markdownRenderer,
            IOptionsMonitor<GeminiOptions> geminiOptions)
        {
            _context = context;
            _aiChatService = aiChatService;
            _toolService = toolService;
            _markdownRenderer = markdownRenderer;
            _geminiOptions = geminiOptions;
        }

        // GET: /AI
        [HttpGet]
        public async Task<IActionResult> Index(int? id = null, string? q = null, bool tooManyRequests = false, bool paused = false)
        {
            ViewData["Title"] = "Trợ lý AI";
            ViewData["ActivePage"] = "AI";

            if (tooManyRequests)
            {
                TempData["ErrorMessage"] = "Bạn đang gửi yêu cầu quá nhanh. Vui lòng đợi một phút rồi thử lại.";
            }

            var model = await BuildOverviewModelAsync(User.GetUserId(), id, q);
            model.DraftMessage = TempData["DraftMessage"] as string ?? model.DraftMessage;
            if (paused || TempData["PausePendingAi"] is true || tooManyRequests)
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

                if (!await TryProcessPendingMessageAsync(userId, conv.Id, userMessage.Id))
                {
                    return RedirectToAction(nameof(Index), new { id = conv.Id, paused = true });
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

            var ok = await TryProcessPendingMessageAsync(userId, conv.Id, userMsg.Id);
            return RedirectToAction(nameof(Index), ok ? new { id = conv.Id } : new { id = conv.Id, paused = true });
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

            var ok = true;
            if (latestMessage?.Role == "user")
            {
                ok = await TryProcessPendingMessageAsync(userId, conversationId, latestMessage.Id);
            }

            return RedirectToAction(nameof(Index), ok ? new { id = conversationId } : new { id = conversationId, paused = true });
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

            var editableProjectIds = await (from m in _context.ProjectMembers.AsNoTracking()
                                            join r in _context.ProjectRoles.AsNoTracking() on m.ProjectRoleId equals r.Id
                                            where m.UserId == userId && (r.Name.ToLower() == "manager" || r.Name.ToLower() == "member")
                                            select m.ProjectId).ToListAsync();
            editableProjectIds.AddRange(await _context.Projects.AsNoTracking().Where(p => p.CreatedBy == userId).Select(p => p.Id).ToListAsync());
            editableProjectIds = editableProjectIds.Distinct().ToList();

            var zaloProjects = editableProjectIds.Count == 0
                ? new List<TaskProjectOption>()
                : await _context.Projects.AsNoTracking()
                    .Where(p => editableProjectIds.Contains(p.Id))
                    .OrderBy(p => p.Name)
                    .Select(p => new TaskProjectOption { Id = p.Id, Name = p.Name })
                    .ToListAsync();

            var zaloCategories = await _context.TaskCategories.AsNoTracking()
                .Where(c => c.UserId == userId)
                .OrderBy(c => c.Name)
                .Select(c => new TaskCategoryOption { Id = c.Id, Name = c.Name, Color = c.Color })
                .ToListAsync();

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
                SuggestedPrompts = GetSuggestedPrompts(),
                Projects = zaloProjects,
                Categories = zaloCategories
            };
        }

        private async Task<bool> TryProcessPendingMessageAsync(int userId, int conversationId, int userMessageId)
        {
            try
            {
                await ProcessPendingUserMessageAsync(userId, conversationId, userMessageId);
                return true;
            }
            catch (AiConfigurationException ex)
            {
                TempData["PausePendingAi"] = true;
                TempData["ErrorMessage"] = ex.Message;
                return false;
            }
            catch (AiServiceException ex)
            {
                TempData["PausePendingAi"] = true;
                TempData["ErrorMessage"] = ex.Message;
                return false;
            }
            catch (TaskCanceledException)
            {
                TempData["PausePendingAi"] = true;
                TempData["ErrorMessage"] = "Gemini API phản hồi quá lâu. Prompt đã được lưu; bạn có thể mở lại hội thoại hoặc thử câu hỏi ngắn gọn hơn.";
                return false;
            }
            catch (HttpRequestException)
            {
                TempData["PausePendingAi"] = true;
                TempData["ErrorMessage"] = "Không kết nối được tới máy chủ Google Gemini API. Hãy kiểm tra kết nối mạng rồi thử lại.";
                return false;
            }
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
                var maxHistory = Math.Clamp(_geminiOptions.CurrentValue.MaxHistoryMessages, 2, 40);
                var history = await _context.AiMessages.AsNoTracking()
                    .Where(m => m.ConversationId == conversationId && m.Id <= userMessageId)
                    .OrderByDescending(m => m.Id)
                    .Take(maxHistory)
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

                var tools = _toolService.GetToolDeclarations();
                var reply = await _aiChatService.GenerateReplyAsync(
                    promptMessages,
                    tools,
                    (toolName, args) => _toolService.ExecuteToolAsync(userId, toolName, args));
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
            var activeProjectIds = activeProjects.Select(p => p.Id).ToArray();
            var projectMemberLookup = activeProjectIds.Length == 0
                ? new Dictionary<int, HashSet<int>>()
                : (await _context.ProjectMembers.AsNoTracking()
                    .Where(m => activeProjectIds.Contains(m.ProjectId))
                    .Select(m => new { m.ProjectId, m.UserId })
                    .ToListAsync())
                    .GroupBy(x => x.ProjectId)
                    .ToDictionary(g => g.Key, g => g.Select(x => x.UserId).ToHashSet());
            var projectMilestoneCounts = activeProjectIds.Length == 0
                ? new Dictionary<int, int>()
                : await _context.ProjectMilestones.AsNoTracking()
                    .Where(m => activeProjectIds.Contains(m.ProjectId))
                    .GroupBy(m => m.ProjectId)
                    .ToDictionaryAsync(g => g.Key, g => g.Count());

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

            var monthBudgetCount = await _context.Budgets.AsNoTracking()
                .CountAsync(b => b.UserId == userId && b.Month == today.Month && b.Year == today.Year);

            var lifeLogs7d = await _context.LifestyleLogs.AsNoTracking()
                .Where(l => l.UserId == userId && l.LogDate >= todayDate.AddDays(-6) && l.LogDate <= todayDate)
                .ToListAsync();
            var todayLife = lifeLogs7d.FirstOrDefault(l => l.LogDate == todayDate);
            var activePlansCount = await _context.LifestylePlans.AsNoTracking()
                .CountAsync(lp => lp.UserId == userId && lp.IsActive);

            var notesCount = await _context.Notes.AsNoTracking().CountAsync(n => n.UserId == userId);
            var docsCount = await _context.Documents.AsNoTracking().CountAsync(d => d.UserId == userId);

            var sb = new StringBuilder();
            sb.AppendLine("Bạn là Trợ lý AI cá nhân của hệ thống quản lý cuộc sống LifeHub.");
            sb.AppendLine($"Thời gian hiện tại: {dayOfWeekVi}, ngày {now:dd/MM/yyyy} (ISO: {now:yyyy-MM-dd}), lúc {now:HH:mm}.");
            sb.AppendLine("Quy tắc bắt buộc:");
            sb.AppendLine("- Trò chuyện tự nhiên, thân thiện, rõ ràng bằng tiếng Việt; trình bày Markdown gọn gàng.");
            sb.AppendLine("- Sử dụng CHÍNH XÁC ngày giờ hiện tại và dữ liệu cá nhân dưới đây; TUYỆT ĐỐI không tự bịa số liệu hay nội dung chưa có.");
            sb.AppendLine("- Khi người dùng yêu cầu xem chi tiết, tạo mới, sửa, cập nhật tiến độ, check-in, đánh dấu xong hoặc ghi nhận dữ liệu ở bất kỳ phân hệ nào của LifeHub (Dự án & thành viên/milestone, Task/Subtask/bình luận, Lịch trình/Sự kiện, Học kỳ/Môn học/Thời khóa biểu/Bài tập/Điểm, Mục tiêu OKR/Key Result, Thói quen, Lối sống/giấc ngủ/vận động/nước uống, Tài chính/Ví/Ngân sách/Tiết kiệm, Ghi chú & Tài liệu), BẮT BUỘC gọi công cụ (function calling) tương ứng — không bao giờ tự bịa là đã tạo/cập nhật khi chưa gọi công cụ.");
            sb.AppendLine("- Trước khi đọc sâu hoặc sửa/xóa trạng thái dữ liệu có sẵn (ví dụ xem số thành viên dự án, sửa task/event, cập nhật Key Result, kiểm tra ngân sách, tìm ghi chú/tài liệu Drive), hãy gọi `get_project_details`, `list_user_items`, `get_study_summary`, `get_budget_status`, `get_lifestyle_summary` hoặc `search_notes_and_documents` để lấy đúng ID và số liệu thật.");
            sb.AppendLine("- Nếu trong cùng một câu có CẢ phần làm được lẫn phần KHÔNG làm được (do ngoài phạm vi LifeHub, vượt giới hạn hệ thống hoặc không thuộc quyền khách hàng như chỉnh cấu hình Admin/dữ liệu người khác): HÃY làm trọn vẹn phần hợp lệ trước bằng công cụ, rồi từ chối phần còn lại thật tự nhiên kèm lý do cụ thể.");
            sb.AppendLine("- Khi công cụ trả về `url`, hãy gắn đường dẫn Markdown ngắn gọn để người dùng bấm xem ngay (ví dụ: `[Xem chi tiết](/Project/Details/5)`).");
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
                var mIds = projectMemberLookup.TryGetValue(p.Id, out var mSet) ? new HashSet<int>(mSet) : new HashSet<int>();
                mIds.Add(p.CreatedBy);
                var msCount = projectMilestoneCounts.GetValueOrDefault(p.Id, 0);
                sb.AppendLine($"   - [ID {p.Id}] {p.Name} ({p.Status}, tiến độ {p.ProgressPercent}%, {mIds.Count} thành viên, {msCount} cột mốc, hạn: {due})");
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
            sb.AppendLine($"7) Tài chính tháng {today:MM/yyyy}: Thu {monthlyIncome.ToString("N0", vi)} ₫, Chi {monthlyExpense.ToString("N0", vi)} ₫, Chênh lệch {(monthlyIncome - monthlyExpense).ToString("N0", vi)} ₫; Tổng số dư ví đang bật: {totalWalletBalance.ToString("N0", vi)} ₫; Ngân sách tháng đang đặt: {monthBudgetCount} danh mục.");
            foreach (var sg in savingGoals)
            {
                sb.AppendLine($"   - Mục tiêu tiết kiệm: {sg.Title} ({(sg.CurrentAmount ?? 0m).ToString("N0", vi)} / {sg.TargetAmount.ToString("N0", vi)} ₫)");
            }

            var avgSleep7d = lifeLogs7d.Where(l => l.SleepHours.HasValue).Select(l => l.SleepHours!.Value).DefaultIfEmpty(0m).Average();
            var act7d = lifeLogs7d.Sum(l => l.PhysicalActivityMinutes ?? 0);
            sb.AppendLine($"8) Lối sống: Hôm nay nước {(todayLife?.WaterMl ?? 0)} ml, ngủ {(todayLife?.SleepHours?.ToString("0.0") ?? "chưa ghi")} giờ, vận động {(todayLife?.PhysicalActivityMinutes ?? 0)} phút; Trung bình ngủ 7 ngày: {(avgSleep7d > 0 ? avgSleep7d.ToString("0.0") + " giờ" : "chưa có")}, tổng vận động 7 ngày: {act7d} phút; Kế hoạch sinh hoạt đang bật: {activePlansCount}.");
            sb.AppendLine($"9) Kiến thức & Tài liệu: {notesCount} ghi chú và {docsCount} tài liệu.");
            sb.AppendLine();
            sb.AppendLine("QUY TẮC GỌI TOOL & ĐIỀN THAM SỐ (BẮT BUỘC):");
            sb.AppendLine("- Luôn tách và điền đúng từng thông tin vào đúng tham số cấu trúc của tool (ví dụ: title, start_datetime, end_time, reminder_minutes, location, recurrence, event_type, priority, deadline, estimated_minutes, category_keyword, alert_threshold_percent...).");
            sb.AppendLine("- TUYỆT ĐỐI KHÔNG nhét thông tin nhắc nhở (như 'nhắc trước 15 phút'), ngày giờ, địa điểm hay lặp lại vào ô description/notes khi tool đã có tham số riêng. Nếu không có ghi chú phụ nào khác thì để description trống/null.");
            sb.AppendLine("- Ví dụ chuẩn: User nói 'Đặt lịch đá banh 8h tối mai, nhắc trước 15 phút' -> gọi create_event(title='Đá banh', start_datetime='<ngày mai>T20:00', event_type='life', reminder_minutes=15), KHÔNG điền description.");
            sb.AppendLine("- Nếu user nói giờ chưa rõ sáng/tối (VD '8 giờ'), hãy suy luận hợp lý theo giờ hiện tại/ngữ cảnh hoặc nêu rõ đã đặt 08:00 hay 20:00 trong câu trả lời.");
            sb.AppendLine("- Với các tool XÓA (delete_*, remove_project_member): nếu yêu cầu chưa rõ mục nào hoặc có thể gây mất nhiều dữ liệu (như xóa dự án/môn học/học kỳ), hãy hỏi xác nhận lại tên mục trước khi xóa.");

            return sb.ToString();
        }

        private static List<AIPromptSuggestion> GetSuggestedPrompts() => new()
        {
            new()
            {
                Category = "DỰ ÁN & TASK",
                AccentColor = "#ea580c",
                Title = "Tạo dự án & chia việc tự động",
                Prompt = "Xem các dự án hiện có (kèm số lượng thành viên), hoặc giúp mình tạo 1 dự án mới kèm cột mốc và các task ưu tiên."
            },
            new()
            {
                Category = "LỊCH TRÌNH & LỐI SỐNG",
                AccentColor = "#0d9488",
                Title = "Lên lịch ôn tập & ghi sinh hoạt",
                Prompt = "Tạo lịch trình ôn tập 2 tiếng vào tối mai lúc 19:30 và ghi nhận hôm nay mình đã uống 500 ml nước, chạy bộ 30 phút."
            },
            new()
            {
                Category = "HỌC TẬP & OKR",
                AccentColor = "#2563eb",
                Title = "Kiểm tra điểm mục tiêu & bài tập",
                Prompt = "Tổng hợp tiến độ học tập, điểm số các môn, bài tập sắp đến hạn và các mục tiêu OKR của mình."
            },
            new()
            {
                Category = "TÀI CHÍNH & GHI CHÚ",
                AccentColor = "#4f46e5",
                Title = "Soát ngân sách & tìm tài liệu",
                Prompt = "Kiểm tra tình hình thu chi, ngân sách tháng này, các thói quen chưa check-in và tìm giúp mình các ghi chú/tài liệu gần đây."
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
