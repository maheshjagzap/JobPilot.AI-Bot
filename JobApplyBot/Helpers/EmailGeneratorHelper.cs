namespace JobApplyBot.Helpers;

public static class EmailGeneratorHelper
{
    /// <summary>
    /// Generates an appropriate email subject for the recruiter.
    /// Uses the recruiter's job title and the candidate's name.
    /// Falls back gracefully when data is missing.
    /// </summary>
    public static string GenerateSubject(string? jobTitle, string? candidateName)
    {
        var name = string.IsNullOrWhiteSpace(candidateName) ? "Applicant" : candidateName.Trim();

        if (string.IsNullOrWhiteSpace(jobTitle))
            return $"Software Developer Application – {name}";

        return $"Application for {jobTitle.Trim()} – {name}";
    }

    /// <summary>
    /// Generic subject for Quick Email sends, where no company or job
    /// information is known. Uses the candidate name when available.
    /// </summary>
    public static string GenerateQuickSubject(string? candidateName)
    {
        var name = string.IsNullOrWhiteSpace(candidateName) ? "Applicant" : candidateName.Trim();
        return $"Application for Software Developer Position – {name}";
    }

    /// <summary>
    /// Resolves only the candidate name placeholder for Quick Email sends.
    /// Company and job-title placeholders are left exactly as saved because
    /// that information is unknown for quick sends.
    /// </summary>
    public static string ResolveCandidatePlaceholder(string templateBody, string? candidateName)
    {
        return templateBody
            .Replace("{CandidateName}", candidateName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Resolves optional placeholders in the user's template body.
    /// Only replaces placeholders the user explicitly included.
    /// Never rewrites or modifies any other part of the message.
    /// </summary>
    public static string ResolvePlaceholders(
        string templateBody,
        string? candidateName,
        string? companyName,
        string? jobTitle)
    {
        return templateBody
            .Replace("{CandidateName}", candidateName ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{CompanyName}",   companyName  ?? string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{JobTitle}",      jobTitle     ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }
}
