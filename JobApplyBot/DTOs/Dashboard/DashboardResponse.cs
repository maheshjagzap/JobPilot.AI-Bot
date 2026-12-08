namespace JobApplyBot.DTOs.Dashboard;

public class DashboardStatsResponse
{
    public int TotalResumes { get; set; }
    public string? DefaultResumeFileName { get; set; }
    public int TotalRecruiters { get; set; }
    public int ActiveRecruiters { get; set; }
    public int TotalEmailsSent { get; set; }
    public int PendingApplications { get; set; }
    public int FailedApplications { get; set; }
    public int TotalApplications { get; set; }
    public int TotalTemplates { get; set; }
}

public class RecentApplicationItem
{
    public int Id { get; set; }
    public string RecruiterEmail { get; set; } = null!;
    public string? RecruiterName { get; set; }
    public string? CompanyName { get; set; }
    public string Subject { get; set; } = null!;
    public string Status { get; set; } = null!;
    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class DashboardResumeItem
{
    public int Id { get; set; }
    public string FileName { get; set; } = null!;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public bool HasAnalysis { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class RecruiterStatsItem
{
    public int RecruiterId { get; set; }
    public string Email { get; set; } = null!;
    public string? RecruiterName { get; set; }
    public string? CompanyName { get; set; }
    public int TotalApplications { get; set; }
    public string? LastStatus { get; set; }
    public DateTime? LastSentAt { get; set; }
}
