namespace JobApplyBot.Models;

public class EmailLog
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public string RecipientEmail { get; set; } = null!;
    public string Subject { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string? ErrorMessage { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation
    public Application Application { get; set; } = null!;
}
