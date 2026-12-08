using System.Text;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using JobApplyBot.DTOs.Resume;
using UglyToad.PdfPig;

namespace JobApplyBot.Helpers;

public static class ResumeAnalysisHelper
{
    // ── Known technical skills for detection ─────────────────────────────
    private static readonly string[] KnownSkills =
    {
        "c#", ".net", "asp.net", "entity framework", "sql", "sql server", "mysql", "postgresql",
        "mongodb", "redis", "azure", "aws", "docker", "kubernetes", "git", "github",
        "javascript", "typescript", "react", "angular", "vue", "node.js", "express",
        "html", "css", "bootstrap", "tailwind",
        "python", "django", "flask", "java", "spring", "kotlin", "swift",
        "rest", "api", "microservices", "rabbitmq", "kafka",
        "linq", "wpf", "maui", "blazor", "signalr", "wcf",
        "unit testing", "xunit", "nunit", "moq", "selenium",
        "agile", "scrum", "jira", "ci/cd", "devops", "linux",
        "power bi", "excel", "xml", "json", "graphql"
    };

    private static readonly string[] ExperienceSectionKeywords =
        { "experience", "work history", "employment", "career", "professional background" };

    private static readonly string[] EducationKeywords =
        { "education", "qualification", "degree", "university", "college", "academic" };

    private static readonly string[] SkillsKeywords =
        { "skills", "technologies", "technical skills", "competencies", "expertise" };

    private static readonly string[] ProjectsKeywords =
        { "projects", "project", "portfolio", "achievements", "accomplishments" };

    private static readonly string[] SummaryKeywords =
        { "summary", "objective", "profile", "about me", "introduction", "overview" };

    // ── Public entry point ────────────────────────────────────────────────
    public static ResumeAnalysisResponse Analyze(string fullFilePath, string fileName, int resumeId)
    {
        var text = ExtractText(fullFilePath);
        return AnalyzeText(text, fileName, resumeId);
    }

    // ── Text extraction ───────────────────────────────────────────────────
    public static string ExtractText(string fullFilePath)
    {
        var ext = Path.GetExtension(fullFilePath).ToLowerInvariant();
        return ext switch
        {
            ".pdf"  => ExtractFromPdf(fullFilePath),
            ".docx" => ExtractFromDocx(fullFilePath),
            _       => string.Empty
        };
    }

    private static string ExtractFromPdf(string path)
    {
        var sb = new StringBuilder();
        using var doc = PdfDocument.Open(path, new ParsingOptions { UseLenientParsing = true });
        foreach (var page in doc.GetPages())
        {
            try { sb.AppendLine(page.Text); }
            catch { /* skip unreadable pages */ }
        }
        return sb.ToString();
    }

    private static string ExtractFromDocx(string path)
    {
        var sb = new StringBuilder();
        using var doc = WordprocessingDocument.Open(path, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body == null) return string.Empty;
        foreach (var para in body.Descendants<DocumentFormat.OpenXml.Wordprocessing.Paragraph>())
        {
            try { sb.AppendLine(para.InnerText); }
            catch { /* skip unreadable paragraphs */ }
        }
        return sb.ToString();
    }

    // ── Core analysis ─────────────────────────────────────────────────────
    private static ResumeAnalysisResponse AnalyzeText(string text, string fileName, int resumeId)
    {
        // Guard against null/empty text from unreadable files
        text ??= string.Empty;

        var lower    = text.ToLowerInvariant();
        var lines    = text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                           .Select(l => l.Trim())
                           .Where(l => l.Length > 0)
                           .ToList();
        var warnings = new List<string>();

        var result = new ResumeAnalysisResponse
        {
            ResumeId     = resumeId,
            FileName     = fileName,
            AnalysisDate = DateTime.UtcNow,
            TextLength   = text.Length
        };

        // ── Contact info ─────────────────────────────────────────────────
        result.Email  = ExtractEmail(text);
        result.Phone  = ExtractPhone(text);
        result.CandidateName = ExtractName(lines);
        result.HasContactInfo = result.Email != null || result.Phone != null;

        if (result.Email == null)   warnings.Add("Email address not found in resume.");
        if (result.Phone == null)   warnings.Add("Phone number not found in resume.");
        if (result.CandidateName == null) warnings.Add("Candidate name could not be detected.");

        // ── Sections ─────────────────────────────────────────────────────
        result.HasExperienceSection = ContainsAnyKeyword(lower, ExperienceSectionKeywords);
        result.HasEducationSection  = ContainsAnyKeyword(lower, EducationKeywords);
        result.HasSkillsSection     = ContainsAnyKeyword(lower, SkillsKeywords);
        result.HasProjectsSection   = ContainsAnyKeyword(lower, ProjectsKeywords);

        bool hasSummary = ContainsAnyKeyword(lower, SummaryKeywords);

        // ── Missing sections list ─────────────────────────────────────────
        var missing = new List<string>();
        if (!result.HasContactInfo)       missing.Add("Contact Information");
        if (!result.HasSkillsSection)     missing.Add("Skills");
        if (!result.HasExperienceSection) missing.Add("Work Experience");
        if (!result.HasEducationSection)  missing.Add("Education");
        if (!result.HasProjectsSection)   missing.Add("Projects");
        if (!hasSummary)                  missing.Add("Summary / Objective");
        result.MissingSections = missing;

        // ── Skills detection ──────────────────────────────────────────────
        result.Skills = KnownSkills
            .Where(s => lower.Contains(s))
            .Select(s => ToTitleCase(s))
            .ToList();

        // ── Experience years ──────────────────────────────────────────────
        result.ExperienceYears = ExtractExperienceYears(text);

        // ── Summary (first summary-like paragraph) ────────────────────────
        result.Summary = ExtractSummaryParagraph(lines);

        // ── Length check ─────────────────────────────────────────────────
        if (text.Length < 500)
            warnings.Add("Resume text is very short. It may not be parsed correctly or may lack content.");
        if (text.Length > 10000)
            warnings.Add("Resume text is unusually long. Consider trimming unnecessary content.");

        // ── Duplicate content check (simple) ─────────────────────────────
        var dupWarning = CheckDuplicateLines(lines);
        if (dupWarning != null) warnings.Add(dupWarning);

        result.Warnings = warnings;

        // ── Heuristic score (internal rule-based, NOT an ATS score) ───────
        result.HeuristicScore = CalculateHeuristicScore(result);

        return result;
    }

    // ── Extraction helpers ────────────────────────────────────────────────
    private static string? ExtractEmail(string text)
    {
        var match = Regex.Match(text, @"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}");
        return match.Success ? match.Value : null;
    }

    private static string? ExtractPhone(string text)
    {
        // Matches common formats: +91 98765 43210, (123) 456-7890, 1234567890
        var match = Regex.Match(text,
            @"(\+?\d{1,3}[\s\-]?)?(\(?\d{3}\)?[\s\-]?\d{3}[\s\-]?\d{4}|\d{10})");
        return match.Success ? match.Value.Trim() : null;
    }

    private static string? ExtractName(List<string> lines)
    {
        // Heuristic: the first non-empty line that is 2–5 words, all words capitalised,
        // no digits, no special characters beyond a hyphen — likely a name.
        foreach (var line in lines.Take(10))
        {
            if (Regex.IsMatch(line, @"^[A-Z][a-zA-Z]+(\s[A-Z][a-zA-Z\-]+){1,4}$"))
                return line;
        }
        return null;
    }

    private static decimal? ExtractExperienceYears(string text)
    {
        // "5 years", "5+ years", "five years", "5.5 years of experience"
        var match = Regex.Match(text,
            @"(\d+(\.\d+)?)\s*\+?\s*years?\s*(of\s*)?(experience|exp)?",
            RegexOptions.IgnoreCase);
        if (match.Success && decimal.TryParse(match.Groups[1].Value, out var years))
            return years;
        return null;
    }

    private static string? ExtractSummaryParagraph(List<string> lines)
    {
        bool inSummary = false;
        foreach (var line in lines)
        {
            if (ContainsAnyKeyword(line.ToLowerInvariant(), SummaryKeywords))
            {
                inSummary = true;
                continue;
            }
            if (inSummary && line.Length > 40)
                return line;
        }
        return null;
    }

    private static bool ContainsAnyKeyword(string text, string[] keywords)
        => keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static string? CheckDuplicateLines(List<string> lines)
    {
        var seen      = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int dupCount  = 0;
        foreach (var line in lines.Where(l => l.Length > 20))
        {
            if (!seen.Add(line)) dupCount++;
        }
        return dupCount > 3
            ? $"{dupCount} repeated lines detected. Review the resume for duplicate content."
            : null;
    }

    private static string ToTitleCase(string s)
        => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s);

    // ── Heuristic score ───────────────────────────────────────────────────
    /// <summary>
    /// Internal rule-based score (0–100). NOT a certified ATS score.
    /// Points are awarded for each section present and contact info found.
    /// </summary>
    private static int CalculateHeuristicScore(ResumeAnalysisResponse r)
    {
        int score = 0;
        if (r.HasContactInfo)       score += 15;
        if (r.Email != null)        score += 10;
        if (r.Phone != null)        score += 5;
        if (r.HasSkillsSection)     score += 15;
        if (r.HasExperienceSection) score += 20;
        if (r.HasEducationSection)  score += 15;
        if (r.HasProjectsSection)   score += 10;
        if (r.Skills.Count >= 5)    score += 10;
        return Math.Min(score, 100);
    }
}
