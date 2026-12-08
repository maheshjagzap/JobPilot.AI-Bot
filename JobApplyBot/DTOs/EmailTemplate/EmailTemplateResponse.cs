namespace JobApplyBot.DTOs.EmailTemplate;

public class EmailTemplateResponse
{
    public int Id { get; set; }
    public string TemplateName { get; set; } = null!;
    public string? SubjectTemplate { get; set; }
    public string UniversalMessage { get; set; } = null!;
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
