namespace JobApplyBot.DTOs.Application;

public class QuickSendRequest
{
    /// <summary>One or more HR email addresses. No recruiter details required.</summary>
    public List<string> EmailAddresses { get; set; } = new();
}

public class QuickSendResponse
{
    /// <summary>Identifier shared by every application created by this request.</summary>
    public string BatchId { get; set; } = null!;

    public int TotalRecipients { get; set; }
    public int Created { get; set; }
    public int Skipped { get; set; }

    /// <summary>Valid-format addresses that were skipped because the recipient
    /// already has a pending, processing, or sent application.</summary>
    public List<string> SkippedEmails { get; set; } = new();

    /// <summary>Addresses rejected by validation (never stored or sent).</summary>
    public List<string> InvalidEmails { get; set; } = new();

    public string Subject { get; set; } = null!;
    public string ResumeFileName { get; set; } = null!;
    public string TemplateName { get; set; } = null!;

    public List<ApplicationResponse> Applications { get; set; } = new();
}

public class QuickSendStatusResponse
{
    public string BatchId { get; set; } = null!;
    public int Total { get; set; }
    public int Pending { get; set; }
    public int Processing { get; set; }
    public int Sent { get; set; }
    public int Failed { get; set; }
    public bool IsFinished { get; set; }
    public List<QuickSendRecipientStatus> Recipients { get; set; } = new();
}

public class QuickSendRecipientStatus
{
    public int ApplicationId { get; set; }
    public string Email { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string? ErrorMessage { get; set; }
    public DateTime? SentAt { get; set; }
}
