namespace JobApplyBot.DTOs.Application;

/// <summary>Lightweight response for no-DB mode — only the fields we actually have.</summary>
public class ApplicationResponse
{
    public int    Id             { get; set; }
    public string RecruiterEmail { get; set; } = null!;
    public string Subject        { get; set; } = null!;
    public string Status         { get; set; } = null!;
    public DateTime? SentAt      { get; set; }
    public DateTime  CreatedAt   { get; set; }
}
