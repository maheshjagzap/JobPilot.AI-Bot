namespace JobApplyBot.Models;

public class Application
{
    public int Id { get; set; }
    public int RecruiterId { get; set; }
    public int ResumeId { get; set; }
    public int EmailTemplateId { get; set; }
    public string Subject { get; set; } = null!;
    public string EmailBody { get; set; } = null!;
    public string Status { get; set; } = "Pending";

    /// <summary>
    /// Identifier shared by all applications created by a single Quick Email
    /// request. Null for applications created through the normal workflow.
    /// </summary>
    public string? BatchId { get; set; }

    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation
    public Recruiter Recruiter { get; set; } = null!;
    public Resume Resume { get; set; } = null!;
    public EmailTemplate EmailTemplate { get; set; } = null!;
    public ICollection<EmailLog> EmailLogs { get; set; } = new List<EmailLog>();
}

public static class ApplicationStatus
{
    public const string Pending    = "Pending";
    public const string Processing = "Processing";
    public const string Sent       = "Sent";
    public const string Failed     = "Failed";
    public const string Skipped    = "Skipped";
}
