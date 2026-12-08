using System.ComponentModel.DataAnnotations;

namespace JobApplyBot.DTOs.Recruiter;

public class RecruiterRequest
{
    [MaxLength(200)]
    public string? RecruiterName { get; set; }

    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = null!;

    [MaxLength(300)]
    public string? CompanyName { get; set; }

    [MaxLength(300)]
    public string? JobTitle { get; set; }

    public string? JobDescription { get; set; }
}
