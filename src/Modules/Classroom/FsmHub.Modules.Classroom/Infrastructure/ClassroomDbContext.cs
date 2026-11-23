using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FsmHub.Modules.Classroom.Infrastructure;

internal sealed class ClassroomDbContext(DbContextOptions<ClassroomDbContext> options) : DbContext(options), IClassroomDb
{
    public const string Schema = "classroom";

    public DbSet<PilotTeacher> PilotTeachers => Set<PilotTeacher>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseTeacher> Teachers => Set<CourseTeacher>();
    public DbSet<CourseClass> Classes => Set<CourseClass>();
    public DbSet<CourseMember> Members => Set<CourseMember>();
    public DbSet<CoursePost> Posts => Set<CoursePost>();
    public DbSet<PostComment> Comments => Set<PostComment>();
    public DbSet<CommentReport> CommentReports => Set<CommentReport>();
    public DbSet<Chapter> Chapters => Set<Chapter>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<CourseFile> Files => Set<CourseFile>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentAttachment> Attachments => Set<AssignmentAttachment>();
    public DbSet<StudentGroup> Groups => Set<StudentGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<Extension> Extensions => Set<Extension>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<SubmissionVersion> Versions => Set<SubmissionVersion>();
    public DbSet<VersionFile> VersionFiles => Set<VersionFile>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<ExportJob> Exports => Set<ExportJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<PilotTeacher>(b =>
        {
            b.ToTable("pilot_teachers");
            b.HasKey(p => p.UserId);
            b.Property(p => p.UserId).ValueGeneratedNever();
        });

        modelBuilder.Entity<Course>(b =>
        {
            b.ToTable("courses");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Title).HasMaxLength(ClassroomRules.TitleMax);
            b.Property(c => c.Description).HasMaxLength(ClassroomRules.DescriptionMax);
            b.Property(c => c.SubjectKey).HasMaxLength(100);
            b.Property(c => c.SubjectName).HasMaxLength(150);
            b.Property(c => c.Program).HasMaxLength(20);
            b.Property(c => c.Semester).HasConversion<string>().HasMaxLength(4);
            b.Property(c => c.AcademicYear).HasMaxLength(9);
            b.Property(c => c.AccessCode).HasMaxLength(7);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(c => c.AccessCode).IsUnique();
        });

        modelBuilder.Entity<CourseTeacher>(b =>
        {
            b.ToTable("course_teachers");
            b.HasKey(t => new { t.CourseId, t.UserId });
            b.Property(t => t.Role).HasConversion<string>().HasMaxLength(16);
            b.HasIndex(t => t.UserId);
        });

        modelBuilder.Entity<CourseClass>(b =>
        {
            b.ToTable("course_classes");
            b.HasKey(c => new { c.CourseId, c.GroupId });
            b.HasIndex(c => c.GroupId);
        });

        modelBuilder.Entity<CourseMember>(b =>
        {
            b.ToTable("course_members");
            b.HasKey(m => new { m.CourseId, m.UserId });
            b.Property(m => m.Source).HasConversion<string>().HasMaxLength(10);
            b.Property(m => m.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(m => m.UserId);
        });

        modelBuilder.Entity<CoursePost>(b =>
        {
            b.ToTable("posts");
            b.HasKey(p => p.Id);
            b.Property(p => p.Id).ValueGeneratedNever();
            b.Property(p => p.Body).HasMaxLength(ClassroomRules.PostMax);
            b.HasIndex(p => new { p.CourseId, p.CreatedAt });
        });

        modelBuilder.Entity<PostComment>(b =>
        {
            b.ToTable("post_comments");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Body).HasMaxLength(ClassroomRules.CommentMax);
            b.Property(c => c.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(c => new { c.PostId, c.CreatedAt });
        });

        modelBuilder.Entity<CommentReport>(b =>
        {
            b.ToTable("comment_reports");
            b.HasKey(r => new { r.CommentId, r.ReporterId });
            b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(24);
        });

        modelBuilder.Entity<Chapter>(b =>
        {
            b.ToTable("chapters");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Title).HasMaxLength(ClassroomRules.TitleMax);
            b.HasIndex(c => new { c.CourseId, c.Position });
        });

        modelBuilder.Entity<Material>(b =>
        {
            b.ToTable("materials");
            b.HasKey(m => m.Id);
            b.Property(m => m.Id).ValueGeneratedNever();
            b.Property(m => m.Kind).HasConversion<string>().HasMaxLength(10);
            b.Property(m => m.Title).HasMaxLength(ClassroomRules.TitleMax);
            b.Property(m => m.Body).HasMaxLength(ClassroomRules.DescriptionMax);
            b.Property(m => m.Url).HasMaxLength(1000);
            b.HasIndex(m => new { m.ChapterId, m.Position });
        });

        modelBuilder.Entity<CourseFile>(b =>
        {
            b.ToTable("files");
            b.HasKey(f => f.Id);
            b.Property(f => f.Id).ValueGeneratedNever();
            b.Property(f => f.Purpose).HasConversion<string>().HasMaxLength(12);
            b.Property(f => f.Kind).HasConversion<string>().HasMaxLength(8);
            b.Property(f => f.StorageKey).HasMaxLength(300);
            b.Property(f => f.ContentType).HasMaxLength(120);
            b.Property(f => f.Sha256).HasMaxLength(64);
            b.Property(f => f.OriginalName).HasMaxLength(200);
            b.HasIndex(f => new { f.CourseId, f.Purpose });
            b.HasIndex(f => new { f.Attached, f.CreatedAt });
        });

        modelBuilder.Entity<Assignment>(b =>
        {
            b.ToTable("assignments");
            b.HasKey(a => a.Id);
            b.Property(a => a.Id).ValueGeneratedNever();
            b.Property(a => a.Title).HasMaxLength(ClassroomRules.TitleMax);
            b.Property(a => a.Statement).HasMaxLength(ClassroomRules.StatementMax);
            b.Property(a => a.MaxPoints).HasPrecision(6, 2);
            b.Property(a => a.Mode).HasConversion<string>().HasMaxLength(12);
            b.Property(a => a.Formation).HasConversion<string>().HasMaxLength(12);
            b.Property(a => a.LatePolicy).HasConversion<string>().HasMaxLength(20);
            b.HasIndex(a => new { a.CourseId, a.DueAt });
        });

        modelBuilder.Entity<AssignmentAttachment>(b =>
        {
            b.ToTable("assignment_attachments");
            b.HasKey(a => new { a.AssignmentId, a.FileId });
        });

        modelBuilder.Entity<StudentGroup>(b =>
        {
            b.ToTable("student_groups");
            b.HasKey(g => g.Id);
            b.Property(g => g.Id).ValueGeneratedNever();
            b.Property(g => g.Name).HasMaxLength(60);
            b.HasIndex(g => g.AssignmentId);
        });

        modelBuilder.Entity<GroupMember>(b =>
        {
            b.ToTable("group_members");
            b.HasKey(m => new { m.GroupId, m.UserId });
            b.Property(m => m.Status).HasConversion<string>().HasMaxLength(8);
            // Un étudiant n'est membre que d'un seul groupe par devoir.
            b.HasIndex(m => new { m.AssignmentId, m.UserId }).IsUnique().HasFilter("status = 'Membre'");
        });

        modelBuilder.Entity<Extension>(b =>
        {
            b.ToTable("extensions");
            b.HasKey(e => e.Id);
            b.Property(e => e.Id).ValueGeneratedNever();
            b.HasIndex(e => e.AssignmentId);
        });

        modelBuilder.Entity<Submission>(b =>
        {
            b.ToTable("submissions");
            b.HasKey(s => s.Id);
            b.Property(s => s.Id).ValueGeneratedNever();
            b.HasIndex(s => new { s.AssignmentId, s.UserId }).IsUnique().HasFilter("user_id IS NOT NULL");
            b.HasIndex(s => new { s.AssignmentId, s.GroupId }).IsUnique().HasFilter("group_id IS NOT NULL");
        });

        modelBuilder.Entity<SubmissionVersion>(b =>
        {
            b.ToTable("submission_versions");
            b.HasKey(v => v.Id);
            b.Property(v => v.Id).ValueGeneratedNever();
            b.HasIndex(v => new { v.SubmissionId, v.Number }).IsUnique();
        });

        modelBuilder.Entity<VersionFile>(b =>
        {
            b.ToTable("version_files");
            b.HasKey(f => new { f.VersionId, f.FileId });
            b.Property(f => f.Name).HasMaxLength(200);
            b.Property(f => f.Sha256).HasMaxLength(64);
            b.HasIndex(f => f.FileId);
        });

        modelBuilder.Entity<Grade>(b =>
        {
            b.ToTable("grades");
            b.HasKey(g => new { g.AssignmentId, g.UserId });
            b.Property(g => g.Points).HasPrecision(6, 2);
            b.Property(g => g.Comment).HasMaxLength(ClassroomRules.GradeCommentMax);
            b.Property(g => g.Status).HasConversion<string>().HasMaxLength(10);
            b.HasIndex(g => g.UserId);
        });

        modelBuilder.Entity<ExportJob>(b =>
        {
            b.ToTable("export_jobs");
            b.HasKey(e => e.Id);
            b.Property(e => e.Id).ValueGeneratedNever();
            b.Property(e => e.Status).HasConversion<string>().HasMaxLength(10);
            b.Property(e => e.StorageKey).HasMaxLength(300);
            b.Property(e => e.Error).HasMaxLength(500);
            b.HasIndex(e => new { e.Status, e.CreatedAt });
        });
    }

    internal static void Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Schema))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Utilisé uniquement par « dotnet ef » pour générer les migrations.</summary>
internal sealed class ClassroomDbContextDesignFactory : IDesignTimeDbContextFactory<ClassroomDbContext>
{
    public ClassroomDbContext CreateDbContext(string[] args)
    {
        var builder = new DbContextOptionsBuilder<ClassroomDbContext>();
        ClassroomDbContext.Configure(builder, Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
            ?? "Host=localhost;Database=fsmhub;Username=fsmhub;Password=design-time-only");
        return new ClassroomDbContext(builder.Options);
    }
}
