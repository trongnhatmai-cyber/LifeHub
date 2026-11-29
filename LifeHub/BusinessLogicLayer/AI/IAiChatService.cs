namespace LifeHub.BusinessLogicLayer.AI
{
    public interface IAiChatService
    {
        Task<string> GenerateReplyAsync(string prompt);

    }
}
