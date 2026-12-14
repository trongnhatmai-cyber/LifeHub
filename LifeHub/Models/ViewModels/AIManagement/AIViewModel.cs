using System;
using System.Collections.Generic;
using System.Net;
using LifeHub.Models.ViewModels.TaskManagement;

namespace LifeHub.Models.ViewModels.AIManagement
{
    /// <summary>
    /// ViewModel chính cho trang Trợ lý AI (Views/AI/Index.cshtml).
    /// Mọi số liệu được AIController tính sẵn từ CSDL của người dùng hiện tại.
    /// </summary>
    public class AIOverviewViewModel
    {
        // 4 thẻ chỉ số đầu trang (đồng bộ chuẩn bố cục study / goal / habit / knowledge)
        public int TotalConversations { get; set; }
        public int TotalMessages { get; set; }
        public int OpenTasksCount { get; set; }
        public int ActiveGoalsAndHabitsCount { get; set; }

        // Tìm kiếm lịch sử hội thoại
        public string? SearchQuery { get; set; }

        // Danh sách cuộc hội thoại bên cột trái
        public List<AIConversationItem> Conversations { get; set; } = new();

        // Cuộc hội thoại đang mở & danh sách tin nhắn
        public AIConversationItem? ActiveConversation { get; set; }
        public List<AIMessageItem> Messages { get; set; } = new();

        // Bản chụp nhanh dữ liệu cá nhân để người dùng biết ngữ cảnh AI đang hỗ trợ
        public AIContextSnapshot ContextSnapshot { get; set; } = new();

        // Các mẫu câu hỏi gợi ý theo từng phân hệ
        public List<AIPromptSuggestion> SuggestedPrompts { get; set; } = new();

        // Giữ lại nội dung đang nhập nếu form gửi tin nhắn báo lỗi validation
        public string DraftMessage { get; set; } = string.Empty;
        public bool HasPendingAiReply { get; set; }

        // Danh sách dự án & danh mục cho modal nhập việc từ Zalo
        public List<TaskProjectOption> Projects { get; set; } = new();
        public List<TaskCategoryOption> Categories { get; set; } = new();
    }

    public class AIConversationItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = "Cuộc trò chuyện mới";
        public string PreviewText { get; set; } = "Chưa có tin nhắn";
        public int MessageCount { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime LastActivityAt { get; set; }
        public bool IsActive { get; set; }

        public string TimeLabel
        {
            get
            {
                var today = DateTime.Today;
                if (LastActivityAt.Date == today)
                    return LastActivityAt.ToString("HH:mm");
                if (LastActivityAt.Date == today.AddDays(-1))
                    return "Hôm qua";
                return LastActivityAt.ToString("dd/MM/yyyy");
            }
        }

        public string RenameAttrs =>
            $" data-open=\"renameConvModal\" data-id=\"{Id}\" data-conv-title=\"{WebUtility.HtmlEncode(Title)}\"";

        public string DeleteAttrs =>
            $" data-open=\"deleteConvModal\" data-id=\"{Id}\" data-name=\"{WebUtility.HtmlEncode(Title)}\"";
    }

    public class AIMessageItem
    {
        public int Id { get; set; }
        public string Role { get; set; } = "assistant"; // "user" | "assistant"
        public string Content { get; set; } = string.Empty;
        public string RenderedContent { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        public bool IsUser => string.Equals(Role, "user", StringComparison.OrdinalIgnoreCase);
        public string AuthorLabel => IsUser ? "Bạn" : "LifeHub AI";
        public string TimeLabel => CreatedAt.ToString("HH:mm · dd/MM");
    }

    public class AIContextSnapshot
    {
        public int TodayTasksCount { get; set; }
        public int OverdueTasksCount { get; set; }
        public int UpcomingAssignmentsCount { get; set; }
        public int ActiveProjectsCount { get; set; }
        public int ActiveGoalsCount { get; set; }
        public int UncheckedHabitsTodayCount { get; set; }
        public int TodayFocusMinutes { get; set; }
        public decimal MonthlyIncome { get; set; }
        public decimal MonthlyExpense { get; set; }
    }

    public class AIPromptSuggestion
    {
        public string Category { get; set; } = string.Empty;
        public string AccentColor { get; set; } = "#0284c7";
        public string Title { get; set; } = string.Empty;
        public string Prompt { get; set; } = string.Empty;
    }
}
