using System.Collections.Generic;

namespace LifeHub.BusinessLogicLayer.AI;

/// <summary>
/// Cấu hình kết nối API Google Gemini và bộ quy tắc phạm vi trả lời cho Trợ lý LifeHub AI.
/// Có thể ghi đè ApiKey bằng `dotnet user-secrets set "Gemini:ApiKey" "..."`
/// và tinh chỉnh Guardrails trong appsettings.json.
/// </summary>
public sealed class GeminiOptions
{
    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "gemini-3.5-flash-lite";

    public double Temperature { get; set; } = 0.25;

    public int MaxOutputTokens { get; set; } = 2048;

    public int MaxHistoryMessages { get; set; } = 16;

    public int MaxToolRounds { get; set; } = 8;

    public GeminiGuardrailOptions Guardrails { get; set; } = new();
}

/// <summary>
/// Cấu hình kiểm soát chủ đề: khóa chặt chatbot trong phạm vi hệ thống LifeHub.
/// </summary>
public sealed class GeminiGuardrailOptions
{
    public bool StrictDomainOnly { get; set; } = true;

    public List<string> AllowedTopics { get; set; } = new()
    {
        "Quản lý công việc (Task, Subtask, bình luận, Kanban, độ ưu tiên, deadline)",
        "Lịch trình & quản lý thời gian (Sự kiện, lịch hẹn, cập nhật lịch, Pomodoro)",
        "Học tập (Học kỳ, môn học, thời khóa biểu, bài tập, kỳ thi, nộp bài, điểm số, tài liệu)",
        "Dự án cá nhân & nhóm (Tạo/sửa dự án, xem số thành viên & vai trò, cột mốc, mời thành viên, phân công task)",
        "Mục tiêu OKR & Key Result (tạo mục tiêu, cập nhật tiến độ kết quả then chốt) & Thói quen (Habit, check-in, tạm dừng/bật lại)",
        "Tài chính cá nhân (Thu chi, ví tiền, ngân sách tháng, mục tiêu tiết kiệm)",
        "Kiến thức & Tài liệu cá nhân (Tạo/sửa/tìm ghi chú và tìm tài liệu Drive trên LifeHub)",
        "Lối sống & sinh hoạt (Giấc ngủ, vận động, lượng nước, cân nặng, tâm trạng, kế hoạch sinh hoạt)",
        "Hướng dẫn sử dụng và thao tác tự động các tính năng dành cho người dùng trên website LifeHub"
    };

    public List<string> BlockedTopics { get; set; } = new()
    {
        "Tin tức thời sự, chính trị, tôn giáo, tranh cãi xã hội",
        "Giải trí, showbiz, thể thao, game, kể chuyện, viết thơ văn/kịch bản",
        "Giải bài tập/viết code thuê hoặc trả lời kiến thức bách khoa không phục vụ việc lập kế hoạch trong LifeHub",
        "Tư vấn y tế, chẩn đoán bệnh, pháp lý, đầu tư tài chính/chứng khoán/crypto"
    };

    public List<string> BlockedKeywords { get; set; } = new();

    public List<string> CustomRules { get; set; } = new();

    public string RefusalMessage { get; set; } =
        "Mình là Trợ lý AI chuyên biệt của **LifeHub**, chỉ hỗ trợ các nội dung liên quan đến công việc, lịch trình, học tập, mục tiêu, thói quen, tài chính cá nhân, ghi chú và thao tác trên hệ thống LifeHub. Bạn hãy hỏi về dữ liệu cá nhân hoặc yêu cầu mình tạo công việc, lịch trình nhé!";
}
