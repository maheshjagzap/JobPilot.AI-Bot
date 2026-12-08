namespace JobApplyBot.DTOs.Resume;

public class ResumeAnalysisResponse
{
    public int ResumeId { get; set; }
    public string FileName { get; set; } = null!;

    // Extracted details
    public string? CandidateName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public decimal? ExperienceYears { get; set; }
    public List<string> Skills { get; set; } = new();
    public string? Summary { get; set; }

    // Quality checks
    public bool HasContactInfo { get; set; }
    public bool HasSkillsSection { get; set; }
    public bool HasExperienceSection { get; set; }
    public bool HasEducationSection { get; set; }
    public bool HasProjectsSection { get; set; }
    public int TextLength { get; set; }
    public List<string> MissingSections { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// Internal heuristic score (0–100). NOT a certified ATS score.
    /// It is calculated from rule-based checks only.
    /// </summary>
    public int HeuristicScore { get; set; }

    public DateTime AnalysisDate { get; set; }
}
