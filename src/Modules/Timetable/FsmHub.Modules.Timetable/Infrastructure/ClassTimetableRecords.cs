using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Timetable.Infrastructure;

internal enum TimetableVersionStatus
{
    /// <summary>Version affichée aux étudiants (une seule à la fois).</summary>
    Current,

    /// <summary>Ancienne version, gardée pour comparaison (une seule).</summary>
    Archived,

    /// <summary>Bloquée par le garde-fou : visible par l'admin, qui peut forcer son application.</summary>
    Rejected,
}

/// <summary>Un import de l'emploi du temps EduPage.</summary>
internal sealed class TimetableVersionRecord
{
    public Guid Id { get; set; }
    public string EdupageNumber { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int? EdupageYear { get; set; }
    public DateOnly? ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }

    /// <summary>Lundi de la semaine A de référence (semaine où commence la validité).</summary>
    public DateOnly WeekAnchor { get; set; }

    /// <summary>Alternance inversée par l'admin : la semaine de référence devient la semaine B.</summary>
    public bool ParityInverted { get; set; }

    public TimetableVersionStatus Status { get; set; }
    public DateTimeOffset FetchedAt { get; set; }
    public DateTimeOffset? AppliedAt { get; set; }
    public bool ForcedByAdmin { get; set; }
    public int SessionCount { get; set; }
    public int ClassCount { get; set; }

    /// <summary>Séances de la version en vigueur au moment de l'import (chiffre « avant » du garde-fou).</summary>
    public int? PreviousSessionCount { get; set; }

    public string? RejectionReason { get; set; }

    /// <summary>Empreinte du contenu : une synchro identique ne crée pas de nouvelle version.</summary>
    public string ContentHash { get; set; } = string.Empty;

    public List<TimetablePeriodRecord> Periods { get; set; } = [];
}

internal sealed class TimetablePeriodRecord
{
    public Guid VersionId { get; set; }
    public int Number { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}

internal sealed class TimetableSessionRecord
{
    public Guid Id { get; set; }
    public Guid VersionId { get; set; }
    public string EdupageCardId { get; set; } = string.Empty;
    public string EdupageLessonId { get; set; } = string.Empty;

    /// <summary>1 = lundi … 6 = samedi.</summary>
    public int Day { get; set; }

    public int StartPeriod { get; set; }
    public int EndPeriod { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public WeekPattern Weeks { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string? Kind { get; set; }

    /// <summary>Noms affichés sur EduPage, sans fiche enseignant.</summary>
    public List<string> Teachers { get; set; } = [];

    public List<string> Rooms { get; set; } = [];
    public List<TimetableSessionClassRecord> Classes { get; set; } = [];
}

/// <summary>Lien séance ↔ classe : plusieurs lignes pour un cours commun à plusieurs classes.</summary>
internal sealed class TimetableSessionClassRecord
{
    public Guid SessionId { get; set; }
    public Guid VersionId { get; set; }
    public string ClassEdupageId { get; set; } = string.Empty;
    public string? Subgroup { get; set; }
    public TimetableSessionRecord Session { get; set; } = null!;
}

internal static class ClassTimetableModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TimetableVersionRecord>(b =>
        {
            b.ToTable("timetable_versions");
            b.HasKey(v => v.Id);
            b.Property(v => v.Id).ValueGeneratedNever();
            b.Property(v => v.EdupageNumber).HasMaxLength(32);
            b.Property(v => v.Label).HasMaxLength(256);
            b.Property(v => v.Status).HasConversion<string>().HasMaxLength(16);
            b.Property(v => v.RejectionReason).HasMaxLength(512);
            b.Property(v => v.ContentHash).HasMaxLength(64);
            b.HasIndex(v => v.Status);
            b.HasMany(v => v.Periods).WithOne().HasForeignKey(p => p.VersionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TimetablePeriodRecord>(b =>
        {
            b.ToTable("timetable_periods");
            b.HasKey(p => new { p.VersionId, p.Number });
        });

        modelBuilder.Entity<TimetableSessionRecord>(b =>
        {
            b.ToTable("timetable_sessions");
            b.HasKey(s => s.Id);
            b.Property(s => s.Id).ValueGeneratedNever();
            b.Property(s => s.EdupageCardId).HasMaxLength(32);
            b.Property(s => s.EdupageLessonId).HasMaxLength(32);
            b.Property(s => s.Weeks).HasConversion<string>().HasMaxLength(8);
            b.Property(s => s.Subject).HasMaxLength(256);
            b.Property(s => s.Kind).HasMaxLength(8);
            b.HasIndex(s => s.VersionId);
            b.HasOne<TimetableVersionRecord>().WithMany().HasForeignKey(s => s.VersionId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(s => s.Classes).WithOne(c => c.Session).HasForeignKey(c => c.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TimetableSessionClassRecord>(b =>
        {
            b.ToTable("timetable_session_classes");
            b.HasKey(c => new { c.SessionId, c.ClassEdupageId });
            b.Property(c => c.ClassEdupageId).HasMaxLength(32);
            b.Property(c => c.Subgroup).HasMaxLength(128);
            b.HasIndex(c => new { c.VersionId, c.ClassEdupageId });
        });
    }
}
