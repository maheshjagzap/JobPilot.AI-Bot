namespace JobApplyBot.Models;

public class CandidateProfile
{
    public int Id { get; set; }
    public int ResumeId { get; set; }
    public string? CandidateName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public decimal? ExperienceYears { get; set; }
    public string? Skills { get; set; }
    public string? Summary { get; set; }
    public string? ExtractedText { get; set; }
    public DateTime? AnalysisDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public Resume Resume { get; set; } = null!;
}
