namespace JobApplyBot.Models;

public class Recruiter
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string? RecruiterName { get; set; }
    public string Email { get; set; } = null!;
    public string? CompanyName { get; set; }
    public string? JobTitle { get; set; }
    public string? JobDescription { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }

    // Navigation
    public User User { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();
}
