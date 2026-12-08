namespace JobApplyBot.Models;

public class Resume
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string FileName { get; set; } = null!;
    public string FilePath { get; set; } = null!;
    public string FileType { get; set; } = null!;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public DateTime UploadedAt { get; set; }

    // Navigation
    public User User { get; set; } = null!;
    public CandidateProfile? CandidateProfile { get; set; }
    public ICollection<Application> Applications { get; set; } = new List<Application>();
}
