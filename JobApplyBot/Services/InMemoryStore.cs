using JobApplyBot.DTOs.EmailTemplate;
using JobApplyBot.DTOs.Resume;

namespace JobApplyBot.Services;

/// <summary>
/// In-memory singleton store — replaces the database for the no-DB deployment.
/// All data is lost on restart; that is intentional for this lightweight mode.
/// </summary>
public class InMemoryStore
{
    // ── Resumes ───────────────────────────────────────────────────────────
    private readonly List<ResumeRecord> _resumes = new();
    private int _resumeIdSeq = 1;

    public IReadOnlyList<ResumeRecord> Resumes => _resumes.AsReadOnly();

    public ResumeRecord AddResume(string fileName, string filePath, string fileType)
    {
        lock (_resumes)
        {
            // If this is the first resume, auto-set it as default
            bool isFirst = _resumes.Count == 0;
            var record = new ResumeRecord
            {
                Id         = _resumeIdSeq++,
                FileName   = fileName,
                FilePath   = filePath,
                FileType   = fileType,
                IsDefault  = isFirst,
                UploadedAt = DateTime.UtcNow
            };
            _resumes.Add(record);
            return record;
        }
    }

    public ResumeRecord? GetResume(int id) => _resumes.FirstOrDefault(r => r.Id == id);
    public ResumeRecord? GetDefaultResume() => _resumes.FirstOrDefault(r => r.IsDefault);

    public bool SetDefaultResume(int id)
    {
        lock (_resumes)
        {
            var target = _resumes.FirstOrDefault(r => r.Id == id);
            if (target == null) return false;
            foreach (var r in _resumes) r.IsDefault = false;
            target.IsDefault = true;
            return true;
        }
    }

    public bool DeleteResume(int id)
    {
        lock (_resumes)
        {
            var r = _resumes.FirstOrDefault(x => x.Id == id);
            if (r == null) return false;
            _resumes.Remove(r);
            return true;
        }
    }

    // ── Email Templates ───────────────────────────────────────────────────
    private readonly List<EmailTemplateRecord> _templates = new();
    private int _templateIdSeq = 1;

    public IReadOnlyList<EmailTemplateRecord> Templates => _templates.AsReadOnly();

    public EmailTemplateRecord AddTemplate(string name, string? subject, string body, bool makeDefault)
    {
        lock (_templates)
        {
            bool isFirst = _templates.Count == 0;
            bool setDefault = makeDefault || isFirst;

            if (setDefault)
                foreach (var t in _templates) t.IsDefault = false;

            var record = new EmailTemplateRecord
            {
                Id               = _templateIdSeq++,
                TemplateName     = name,
                SubjectTemplate  = subject,
                UniversalMessage = body,
                IsDefault        = setDefault,
                IsActive         = true,
                CreatedAt        = DateTime.UtcNow,
                UpdatedAt        = DateTime.UtcNow
            };
            _templates.Add(record);
            return record;
        }
    }

    public EmailTemplateRecord? GetTemplate(int id) => _templates.FirstOrDefault(t => t.Id == id);
    public EmailTemplateRecord? GetDefaultTemplate() => _templates.FirstOrDefault(t => t.IsDefault && t.IsActive);

    public bool SetDefaultTemplate(int id)
    {
        lock (_templates)
        {
            var target = _templates.FirstOrDefault(t => t.Id == id);
            if (target == null || !target.IsActive) return false;
            foreach (var t in _templates) t.IsDefault = false;
            target.IsDefault = true;
            return true;
        }
    }

    public bool UpdateTemplate(int id, string name, string? subject, string body, bool makeDefault)
    {
        lock (_templates)
        {
            var t = _templates.FirstOrDefault(x => x.Id == id);
            if (t == null) return false;
            t.TemplateName     = name;
            t.SubjectTemplate  = subject;
            t.UniversalMessage = body;
            t.UpdatedAt        = DateTime.UtcNow;
            if (makeDefault)
            {
                foreach (var x in _templates) x.IsDefault = false;
                t.IsDefault = true;
            }
            return true;
        }
    }

    public bool DeleteTemplate(int id)
    {
        lock (_templates)
        {
            var t = _templates.FirstOrDefault(x => x.Id == id);
            if (t == null) return false;
            _templates.Remove(t);
            return true;
        }
    }

    // ── Send History (lightweight, in-memory only) ────────────────────────
    private readonly List<SendRecord> _sendHistory = new();
    private int _sendIdSeq = 1;

    public IReadOnlyList<SendRecord> SendHistory => _sendHistory.AsReadOnly();

    public SendRecord AddSendRecord(string batchId, string email, string subject, string body)
    {
        lock (_sendHistory)
        {
            var r = new SendRecord
            {
                Id      = _sendIdSeq++,
                BatchId = batchId,
                Email   = email,
                Subject = subject,
                Body    = body,
                Status  = "Pending",
                CreatedAt = DateTime.UtcNow
            };
            _sendHistory.Add(r);
            return r;
        }
    }

    public void UpdateSendRecord(int id, string status, string? error = null, DateTime? sentAt = null)
    {
        lock (_sendHistory)
        {
            var r = _sendHistory.FirstOrDefault(x => x.Id == id);
            if (r == null) return;
            r.Status  = status;
            r.Error   = error;
            r.SentAt  = sentAt;
        }
    }

    public List<SendRecord> GetBatch(string batchId) =>
        _sendHistory.Where(r => r.BatchId == batchId).ToList();
}

// ── Plain data records (no EF) ─────────────────────────────────────────────

public class ResumeRecord
{
    public int    Id         { get; set; }
    public string FileName   { get; set; } = "";
    public string FilePath   { get; set; } = "";
    public string FileType   { get; set; } = "";
    public bool   IsDefault  { get; set; }
    public DateTime UploadedAt { get; set; }
}

public class EmailTemplateRecord
{
    public int    Id               { get; set; }
    public string TemplateName     { get; set; } = "";
    public string? SubjectTemplate { get; set; }
    public string UniversalMessage { get; set; } = "";
    public bool   IsDefault        { get; set; }
    public bool   IsActive         { get; set; }
    public DateTime CreatedAt      { get; set; }
    public DateTime UpdatedAt      { get; set; }
}

public class SendRecord
{
    public int    Id        { get; set; }
    public string BatchId   { get; set; } = "";
    public string Email     { get; set; } = "";
    public string Subject   { get; set; } = "";
    public string Body      { get; set; } = "";
    public string Status    { get; set; } = "Pending";  // Pending | Sent | Failed
    public string? Error    { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime CreatedAt { get; set; }
}
