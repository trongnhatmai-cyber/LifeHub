using System.ComponentModel.DataAnnotations;

namespace LifeHub.Models.ViewModels.AIManagement
{
    public class CreateConversationInput
    {
        [StringLength(150, ErrorMessage = "Tiêu đề cuộc trò chuyện không được vượt quá 150 ký tự.")]
        public string? Title { get; set; }

        [StringLength(2000, ErrorMessage = "Câu hỏi mở đầu không được vượt quá 2000 ký tự.")]
        public string? InitialPrompt { get; set; }
    }

    public class RenameConversationInput
    {
        [Required(ErrorMessage = "Không tìm thấy cuộc trò chuyện cần đổi tên.")]
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề cuộc trò chuyện.")]
        [StringLength(150, ErrorMessage = "Tiêu đề cuộc trò chuyện không được vượt quá 150 ký tự.")]
        public string Title { get; set; } = string.Empty;
    }

    public class SendMessageInput
    {
        public int? ConversationId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập nội dung câu hỏi cho Trợ lý AI.")]
        [StringLength(2000, ErrorMessage = "Nội dung tin nhắn không được vượt quá 2000 ký tự.")]
        public string Content { get; set; } = string.Empty;
    }

    public class DeleteConversationInput
    {
        [Required(ErrorMessage = "Không xác định được cuộc trò chuyện cần xóa.")]
        public int Id { get; set; }
    }
}
