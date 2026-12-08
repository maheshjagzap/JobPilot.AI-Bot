using System.ComponentModel.DataAnnotations;

namespace JobApplyBot.DTOs.Application;

public class PrepareApplicationRequest
{
    /// <summary>Resume to use for this batch. Leave null to use the user's default resume.</summary>
    public int? ResumeId { get; set; }

    /// <summary>Template to use for this batch. Leave null to use the user's default template.</summary>
    public int? EmailTemplateId { get; set; }

    /// <summary>Specific recruiter IDs to target. Leave empty to target all active recruiters.</summary>
    public List<int> RecruiterIds { get; set; } = new();
}
