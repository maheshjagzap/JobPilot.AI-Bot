namespace JobApplyBot.DTOs.SmtpSettings;

public class SmtpSettingsResponse
{
    public int    Id          { get; set; }
    public string FromEmail   { get; set; } = null!;
    public string FromName    { get; set; } = null!;
    public string SmtpHost    { get; set; } = null!;
    public int    SmtpPort    { get; set; }
    public bool   IsConfigured { get; set; }
    // Password is NEVER returned — only confirmation that one is saved
    public string PasswordHint { get; set; } = null!;
    public DateTime UpdatedAt  { get; set; }
}
