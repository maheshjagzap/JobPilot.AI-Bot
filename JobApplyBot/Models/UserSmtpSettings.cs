namespace JobApplyBot.Models;

/// <summary>
/// Per-user SMTP credentials. Each user stores their own Gmail address
/// and app password so emails are sent from their own account.
/// The password is AES-encrypted at rest; never stored in plain text.
/// </summary>
public class UserSmtpSettings
{
    public int    Id           { get; set; }
    public int    UserId       { get; set; }
    public string SmtpHost     { get; set; } = "smtp.gmail.com";
    public int    SmtpPort     { get; set; } = 587;
    public string FromEmail    { get; set; } = null!;   // e.g. john@gmail.com
    public string FromName     { get; set; } = null!;   // e.g. John Doe
    public string PasswordEncrypted { get; set; } = null!;  // AES-256 encrypted
    public DateTime CreatedAt  { get; set; }
    public DateTime UpdatedAt  { get; set; }

    // Navigation
    public User User { get; set; } = null!;
}
