using System.ComponentModel.DataAnnotations;

namespace JobApplyBot.DTOs.SmtpSettings;

public class SmtpSettingsRequest
{
    /// <summary>Gmail address (or any SMTP username). e.g. john@gmail.com</summary>
    [Required]
    [EmailAddress]
    public string FromEmail { get; set; } = null!;

    /// <summary>Display name shown in the From field of sent emails. e.g. John Doe</summary>
    [Required]
    [MaxLength(200)]
    public string FromName { get; set; } = null!;

    /// <summary>Gmail app password (16-character, no spaces). Never stored in plain text.</summary>
    [Required]
    [MinLength(6)]
    public string AppPassword { get; set; } = null!;

    /// <summary>SMTP host. Defaults to smtp.gmail.com.</summary>
    public string SmtpHost { get; set; } = "smtp.gmail.com";

    /// <summary>SMTP port. Defaults to 587 (STARTTLS).</summary>
    public int SmtpPort { get; set; } = 587;
}
