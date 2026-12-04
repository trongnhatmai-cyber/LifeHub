namespace LifeHub.BusinessLogicLayer.AI
{
    public sealed record AiChatPromptMessage(string Role, string Content);

    public interface IAiChatService
    {
        Task<string> GenerateReplyAsync(string prompt);
        Task<string> GenerateReplyAsync(IReadOnlyList<AiChatPromptMessage> messages);
    }
}
