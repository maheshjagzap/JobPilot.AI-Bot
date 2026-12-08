namespace JobApplyBot.Models;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public DateTime CreatedAt { get; set; }

    // Navigation
    public ICollection<Resume> Resumes { get; set; } = new List<Resume>();
    public ICollection<Recruiter> Recruiters { get; set; } = new List<Recruiter>();
    public ICollection<EmailTemplate> EmailTemplates { get; set; } = new List<EmailTemplate>();
    public UserSmtpSettings? SmtpSettings { get; set; }
}
