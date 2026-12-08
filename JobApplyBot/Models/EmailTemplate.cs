namespace JobApplyBot.Models;

public class EmailTemplate
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string TemplateName { get; set; } = null!;
    public string? SubjectTemplate { get; set; }
    public string UniversalMessage { get; set; } = null!;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Navigation
    public User User { get; set; } = null!;
    public ICollection<Application> Applications { get; set; } = new List<Application>();
}
