using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Identity.Application;

/// <summary>Répercute sur les étudiants les synchronisations de classes faites par le module Groups.</summary>
internal sealed partial class GroupMembershipHandler(
    IIdentityDbContext db,
    FsmHub.Modules.Notifications.Contracts.INotifier notifier,
    TimeProvider clock,
    ILogger<GroupMembershipHandler> logger) : IGroupMembershipHandler
{
    public async Task<int> StartNewAcademicYearAsync(int previousYear, int newYear, CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var count = await db.FlagAllStudentsForReselectionAsync(now, cancellationToken);
        LogNewAcademicYear(previousYear, newYear, count);
        await AccountNotifications.MustReselectAsync(notifier, db, now, cancellationToken);
        return count;
    }

    /// <summary>
    /// Rattachement automatique : ne touche ni à GroupChangedAt (le changement mensuel n'est pas
    /// consommé) ni au rôle (un délégué reste délégué : c'est la même classe). Rechoix obligatoire
    /// uniquement pour les étudiants des classes disparues sans remplaçante.
    /// </summary>
    public async Task<GroupMembershipOutcome> ApplyGroupChangesAsync(
        IReadOnlyList<GroupReplacement> replacements,
        IReadOnlyList<RemovedGroup> removedWithoutReplacement,
        CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        int reassigned = 0, flagged = 0;

        foreach (var replacement in replacements)
        {
            var studentIds = await db.Users
                .Where(u => u.GroupId == replacement.OldGroupId)
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
            if (studentIds.Count == 0)
            {
                continue;
            }

            await db.Users
                .Where(u => u.GroupId == replacement.OldGroupId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.GroupId, replacement.NewGroupId).SetProperty(u => u.UpdatedAt, now), cancellationToken);
            reassigned += studentIds.Count;
            LogReassigned(studentIds.Count, replacement.OldName, replacement.OldGroupId, replacement.NewName, replacement.NewGroupId,
                string.Join(", ", studentIds));
        }

        foreach (var removed in removedWithoutReplacement)
        {
            var count = await db.Users
                .Where(u => u.GroupId == removed.GroupId && !u.MustReselectGroup)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.MustReselectGroup, true).SetProperty(u => u.UpdatedAt, now), cancellationToken);
            flagged += count;
            if (count > 0)
            {
                LogFlagged(count, removed.Name, removed.GroupId);
            }
        }

        if (flagged > 0)
        {
            await AccountNotifications.MustReselectAsync(notifier, db, now, cancellationToken);
        }

        return new GroupMembershipOutcome(reassigned, flagged);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Nouvelle année universitaire {PreviousYear} → {NewYear} : {Count} étudiant(s) doivent rechoisir leur classe.")]
    private partial void LogNewAcademicYear(int previousYear, int newYear, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Rattachement automatique : {Count} étudiant(s) de {OldName} ({OldId}) → {NewName} ({NewId}). Utilisateurs : {UserIds}.")]
    private partial void LogReassigned(int count, string oldName, Guid oldId, string newName, Guid newId, string userIds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Classe {Name} ({Id}) disparue sans remplaçante : {Count} étudiant(s) doivent rechoisir leur classe.")]
    private partial void LogFlagged(int count, string name, Guid id);
}

internal static class StudentGroupQueries
{
    /// <summary>« Nouvelle année universitaire » : tous les étudiants (et délégués) doivent rechoisir leur classe.</summary>
    public static Task<int> FlagAllStudentsForReselectionAsync(this IIdentityDbContext db, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Users
            .Where(u => u.Role == UserRole.Etudiant || u.Role == UserRole.Delegue)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.MustReselectGroup, true).SetProperty(u => u.UpdatedAt, now), cancellationToken);
}
