namespace Pozitron.Api.Entitites;

public class ModerationLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ChatId { get; set; }
    public Guid UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string ContentPreview { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public double Score { get; set; }
    public string Reason { get; set; } = string.Empty;
    public bool IsFalsePositive { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
