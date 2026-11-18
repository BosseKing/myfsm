using FsmHub.Modules.Announcements.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Announcements.Application;

internal interface IAnnouncementsDb
{
    DbSet<Announcement> Announcements { get; }
    DbSet<AnnouncementTarget> Targets { get; }
    DbSet<AnnouncementRevision> Revisions { get; }
    DbSet<AnnouncementFile> Files { get; }
    DbSet<Comment> Comments { get; }
    DbSet<ContentReport> Reports { get; }
    DbSet<ModerationLog> Moderation { get; }
    DbSet<FeedVisit> FeedVisits { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Erreur métier renvoyée en Problem Details (code stable).</summary>
internal sealed class AnnouncementException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>L'appelant, d'après son token et sa classe.</summary>
internal sealed record Caller(Guid UserId, string Role, ClassProfile Class)
{
    public bool IsAdmin => Role == "Admin";
    public bool IsTeacher => Role == "Enseignant";
    public bool IsDelegate => Role == "Delegue";
    public bool IsStudent => Role is "Etudiant" or "Delegue";
}
