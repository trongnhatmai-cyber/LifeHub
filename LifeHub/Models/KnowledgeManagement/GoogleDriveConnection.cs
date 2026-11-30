namespace LifeHub.Models.KnowledgeManagement;

public sealed class GoogleDriveConnection
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string EncryptedRefreshToken { get; set; } = string.Empty;
    public DateTime ConnectedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
