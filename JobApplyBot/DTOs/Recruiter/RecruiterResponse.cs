namespace JobApplyBot.DTOs.Recruiter;

public class RecruiterResponse
{
    public int Id { get; set; }
    public string? RecruiterName { get; set; }
    public string Email { get; set; } = null!;
    public string? CompanyName { get; set; }
    public string? JobTitle { get; set; }
    public string? JobDescription { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}
