using JobApplyBot.Models;
using Microsoft.EntityFrameworkCore;

namespace JobApplyBot.Data;

public class JobApplyBotDbContext : DbContext
{
    public JobApplyBotDbContext(DbContextOptions<JobApplyBotDbContext> options)
        : base(options) { }

    public DbSet<User>             Users             { get; set; }
    public DbSet<Resume>           Resumes           { get; set; }
    public DbSet<CandidateProfile> CandidateProfiles { get; set; }
    public DbSet<Recruiter>        Recruiters        { get; set; }
    public DbSet<EmailTemplate>    EmailTemplates    { get; set; }
    public DbSet<Application>      Applications      { get; set; }
    public DbSet<EmailLog>         EmailLogs         { get; set; }
    public DbSet<UserSmtpSettings> UserSmtpSettings  { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── Users ────────────────────────────────────────────────
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.HasKey(u => u.Id);
            e.Property(u => u.FullName).HasMaxLength(200).IsRequired();
            e.Property(u => u.Email).HasMaxLength(256).IsRequired();
            e.Property(u => u.PasswordHash).HasMaxLength(500).IsRequired();
            e.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasIndex(u => u.Email).IsUnique();
        });

        // ── Resumes ──────────────────────────────────────────────
        modelBuilder.Entity<Resume>(e =>
        {
            e.ToTable("Resumes");
            e.HasKey(r => r.Id);
            e.Property(r => r.FileName).HasMaxLength(300).IsRequired();
            e.Property(r => r.FilePath).HasMaxLength(1000).IsRequired();
            e.Property(r => r.FileType).HasMaxLength(10).IsRequired();
            e.Property(r => r.IsDefault).HasDefaultValue(false);
            e.Property(r => r.IsActive).HasDefaultValue(true);
            e.Property(r => r.UploadedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(r => r.User)
             .WithMany(u => u.Resumes)
             .HasForeignKey(r => r.UserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── CandidateProfiles ────────────────────────────────────
        modelBuilder.Entity<CandidateProfile>(e =>
        {
            e.ToTable("CandidateProfiles");
            e.HasKey(c => c.Id);
            e.Property(c => c.CandidateName).HasMaxLength(200);
            e.Property(c => c.Email).HasMaxLength(256);
            e.Property(c => c.Phone).HasMaxLength(50);
            e.Property(c => c.ExperienceYears).HasColumnType("decimal(4,1)");
            e.Property(c => c.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.Property(c => c.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(c => c.Resume)
             .WithOne(r => r.CandidateProfile)
             .HasForeignKey<CandidateProfile>(c => c.ResumeId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => c.ResumeId).IsUnique();
        });

        // ── Recruiters ───────────────────────────────────────────
        modelBuilder.Entity<Recruiter>(e =>
        {
            e.ToTable("Recruiters");
            e.HasKey(r => r.Id);
            e.Property(r => r.RecruiterName).HasMaxLength(200);
            e.Property(r => r.Email).HasMaxLength(256).IsRequired();
            e.Property(r => r.CompanyName).HasMaxLength(300);
            e.Property(r => r.JobTitle).HasMaxLength(300);
            e.Property(r => r.IsActive).HasDefaultValue(true);
            e.Property(r => r.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(r => r.User)
             .WithMany(u => u.Recruiters)
             .HasForeignKey(r => r.UserId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => new { r.UserId, r.Email }).IsUnique();
        });

        // ── EmailTemplates ───────────────────────────────────────
        modelBuilder.Entity<EmailTemplate>(e =>
        {
            e.ToTable("EmailTemplates");
            e.HasKey(t => t.Id);
            e.Property(t => t.TemplateName).HasMaxLength(200).IsRequired();
            e.Property(t => t.SubjectTemplate).HasMaxLength(500);
            e.Property(t => t.UniversalMessage).IsRequired();
            e.Property(t => t.IsDefault).HasDefaultValue(false);
            e.Property(t => t.IsActive).HasDefaultValue(true);
            e.Property(t => t.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.Property(t => t.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(t => t.User)
             .WithMany(u => u.EmailTemplates)
             .HasForeignKey(t => t.UserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── Applications ─────────────────────────────────────────
        modelBuilder.Entity<Application>(e =>
        {
            e.ToTable("Applications");
            e.HasKey(a => a.Id);
            e.Property(a => a.Subject).HasMaxLength(500).IsRequired();
            e.Property(a => a.EmailBody).IsRequired();
            e.Property(a => a.Status).HasMaxLength(20).HasDefaultValue("Pending");
            e.Property(a => a.BatchId).HasMaxLength(50);
            e.Property(a => a.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(a => a.Recruiter)
             .WithMany(r => r.Applications)
             .HasForeignKey(a => a.RecruiterId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Resume)
             .WithMany(r => r.Applications)
             .HasForeignKey(a => a.ResumeId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.EmailTemplate)
             .WithMany(t => t.Applications)
             .HasForeignKey(a => a.EmailTemplateId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(a => a.BatchId);
        });

        // ── EmailLogs ────────────────────────────────────────────
        modelBuilder.Entity<EmailLog>(e =>
        {
            e.ToTable("EmailLogs");
            e.HasKey(l => l.Id);
            e.Property(l => l.RecipientEmail).HasMaxLength(256).IsRequired();
            e.Property(l => l.Subject).HasMaxLength(500).IsRequired();
            e.Property(l => l.Status).HasMaxLength(20).IsRequired();
            e.Property(l => l.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(l => l.Application)
             .WithMany(a => a.EmailLogs)
             .HasForeignKey(l => l.ApplicationId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ── UserSmtpSettings ─────────────────────────────────────
        modelBuilder.Entity<UserSmtpSettings>(e =>
        {
            e.ToTable("UserSmtpSettings");
            e.HasKey(s => s.Id);
            e.Property(s => s.SmtpHost).HasMaxLength(200).IsRequired();
            e.Property(s => s.SmtpPort).HasDefaultValue(587);
            e.Property(s => s.FromEmail).HasMaxLength(256).IsRequired();
            e.Property(s => s.FromName).HasMaxLength(200).IsRequired();
            e.Property(s => s.PasswordEncrypted).HasMaxLength(1000).IsRequired();
            e.Property(s => s.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.Property(s => s.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
            e.HasOne(s => s.User)
             .WithOne(u => u.SmtpSettings)
             .HasForeignKey<UserSmtpSettings>(s => s.UserId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(s => s.UserId).IsUnique();
        });
    }
}
