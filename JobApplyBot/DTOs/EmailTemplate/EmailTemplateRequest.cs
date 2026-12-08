using System.ComponentModel.DataAnnotations;

namespace JobApplyBot.DTOs.EmailTemplate;

public class EmailTemplateRequest
{
    [Required]
    [MaxLength(200)]
    public string TemplateName { get; set; } = null!;

    [MaxLength(500)]
    public string? SubjectTemplate { get; set; }

    [Required]
    public string UniversalMessage { get; set; } = null!;

    public bool IsDefault { get; set; } = false;
}
