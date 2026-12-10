namespace JobApplyBot.DTOs.Resume;

public class ResumeResponse
{
    public int Id { get; set; }
    public string FileName { get; set; } = null!;
    public string FileType { get; set; } = null!;
    public bool IsDefault { get; set; }
    public DateTime UploadedAt { get; set; }
}
