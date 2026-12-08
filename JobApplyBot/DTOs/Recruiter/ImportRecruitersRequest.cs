using System.ComponentModel.DataAnnotations;

namespace JobApplyBot.DTOs.Recruiter;

/// <summary>
/// A single row in a bulk import. Email is validated per-row inside the
/// controller loop (NOT by model binding) so that one invalid row does not
/// reject the entire batch — it is counted in the import summary instead.
/// </summary>
public class RecruiterImportItem
{
    [MaxLength(200)]
    public string? RecruiterName { get; set; }

    public string? Email { get; set; }   // validated in-loop, may be invalid

    [MaxLength(300)]
    public string? CompanyName { get; set; }

    [MaxLength(300)]
    public string? JobTitle { get; set; }

    public string? JobDescription { get; set; }
}

public class ImportRecruitersRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "Provide at least one recruiter.")]
    public List<RecruiterImportItem> Recruiters { get; set; } = new();
}

public class ImportRecruitersResponse
{
    public int Added { get; set; }
    public int Duplicates { get; set; }
    public int Invalid { get; set; }
    public List<string> DuplicateEmails { get; set; } = new();
    public List<string> InvalidEmails { get; set; } = new();
    public List<RecruiterResponse> AddedRecruiters { get; set; } = new();
}
