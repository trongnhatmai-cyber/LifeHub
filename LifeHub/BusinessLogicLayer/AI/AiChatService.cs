using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LifeHub.BusinessLogicLayer.AI
{
    public sealed class AiChatService : IAiChatService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;

        public AiChatService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _configuration = configuration;
        }

        public Task<string> GenerateReplyAsync(string prompt) =>
            GenerateReplyAsync(new[] { new AiChatPromptMessage("user", prompt) });

        public async Task<string> GenerateReplyAsync(IReadOnlyList<AiChatPromptMessage> messages)
        {
            var model = _configuration["Ollama:Model"] ?? "qwen3.5:4b";

            using var response = await _httpClient.PostAsJsonAsync(
                "http://localhost:11434/api/chat",
                new
                {
                    model,
                    messages = messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
                    stream = false
                });

            response.EnsureSuccessStatusCode();

            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync());

            return json.RootElement
                .GetProperty("message")
                .GetProperty("content")
                .GetString()
                ?? "AI chưa trả về nội dung.";
        }

        private static string? TryGetErrorCode(string responseBody)
        {
            try
            {
                using var json = JsonDocument.Parse(responseBody);
                if (json.RootElement.TryGetProperty("error", out var error) &&
                    error.TryGetProperty("code", out var code))
                {
                    return code.GetString();
                }
            }
            catch (JsonException)
            {
                // Phản hồi lỗi không phải JSON hợp lệ; chỉ giữ lại HTTP status.
            }

            return null;
        }
    }
}
