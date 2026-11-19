using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Fiche d'une salle, identifiée par une clé stable (nom normalisé), jamais par l'identifiant EduPage qui change
/// chaque année. Valeurs « Auto » recalculées à chaque synchro ; valeurs de l'admin prioritaires et jamais écrasées.
/// </summary>
internal sealed class RoomRecord
{
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    /// <summary>Identifiant EduPage de l'année en cours (information, jamais utilisé comme lien).</summary>
    public string? EdupageId { get; set; }

    public string? AutoBuilding { get; set; }
    public RoomType AutoType { get; set; }
    public int? AutoFloor { get; set; }

    public string? Building { get; set; }
    public RoomType? Type { get; set; }
    public int? Floor { get; set; }
    public int? Capacity { get; set; }

    /// <summary>Pas une salle (bureau, département…) : masquée des listes.</summary>
    public bool Hidden { get; set; }

    public DateTimeOffset? AdminUpdatedAt { get; set; }
    public string? AdminUpdatedBy { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public DateTimeOffset LastSeenAt { get; set; }

    public string? EffectiveBuilding => Building ?? AutoBuilding;
    public RoomType EffectiveType => Type ?? AutoType;
    public int? EffectiveFloor => Floor ?? AutoFloor;
}

internal sealed class RoomFavoriteRecord
{
    public Guid UserId { get; set; }
    public string RoomKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>« En fait occupée » : vaut pour un créneau d'une journée, expire à la fin du créneau.</summary>
internal sealed class RoomReportRecord
{
    public Guid Id { get; set; }
    public string RoomKey { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public DateOnly Date { get; set; }
    public int Period { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}

/// <summary>Jour ou période sans cours saisi par l'admin (vacances, semaine d'examens…).</summary>
internal sealed class ClosureRecord
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

internal static class RoomModel
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RoomRecord>(b =>
        {
            b.ToTable("rooms");
            b.HasKey(r => r.Key);
            b.Property(r => r.Key).HasMaxLength(80);
            b.Property(r => r.Name).HasMaxLength(120);
            b.Property(r => r.EdupageId).HasMaxLength(32);
            b.Property(r => r.AutoBuilding).HasMaxLength(80);
            b.Property(r => r.Building).HasMaxLength(80);
            b.Property(r => r.AutoType).HasConversion<string>().HasMaxLength(16);
            b.Property(r => r.Type).HasConversion<string>().HasMaxLength(16);
            b.Property(r => r.AdminUpdatedBy).HasMaxLength(120);
            b.Ignore(r => r.EffectiveBuilding);
            b.Ignore(r => r.EffectiveType);
            b.Ignore(r => r.EffectiveFloor);
        });

        modelBuilder.Entity<RoomFavoriteRecord>(b =>
        {
            b.ToTable("room_favorites");
            b.HasKey(f => new { f.UserId, f.RoomKey });
            b.Property(f => f.RoomKey).HasMaxLength(80);
        });

        modelBuilder.Entity<RoomReportRecord>(b =>
        {
            b.ToTable("room_reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.Id).ValueGeneratedNever();
            b.Property(r => r.RoomKey).HasMaxLength(80);
            b.HasIndex(r => new { r.RoomKey, r.UserId, r.Date, r.Period }).IsUnique();
            b.HasIndex(r => new { r.Date, r.Period });
            b.HasIndex(r => new { r.UserId, r.Date });
        });

        modelBuilder.Entity<ClosureRecord>(b =>
        {
            b.ToTable("closures");
            b.HasKey(c => c.Id);
            b.Property(c => c.Id).ValueGeneratedNever();
            b.Property(c => c.Label).HasMaxLength(120);
            b.Property(c => c.CreatedBy).HasMaxLength(120);
            b.HasIndex(c => new { c.StartDate, c.EndDate });
        });
    }
}
