namespace JobApplyBot.DTOs.Application;

public class ApplicationResponse
{
    public int Id { get; set; }
    public int RecruiterId { get; set; }
    public string RecruiterEmail { get; set; } = null!;
    public string? RecruiterName { get; set; }
    public string? CompanyName { get; set; }
    public string? JobTitle { get; set; }
    public int ResumeId { get; set; }
    public string ResumeFileName { get; set; } = null!;
    public int EmailTemplateId { get; set; }
    public string TemplateName { get; set; } = null!;
    public string Subject { get; set; } = null!;
    public string EmailBody { get; set; } = null!;
    public string Status { get; set; } = null!;
    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PrepareApplicationResponse
{
    public int TotalPrepared { get; set; }
    public int AlreadyPending { get; set; }
    public List<ApplicationResponse> Applications { get; set; } = new();
}
