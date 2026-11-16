using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Identity.Application;

/// <summary>Répercute sur les étudiants les synchronisations de classes faites par le module Groups.</summary>
internal sealed partial class GroupMembershipHandler(
    IIdentityDbContext db,
    TimeProvider clock,
    ILogger<GroupMembershipHandler> logger) : IGroupMembershipHandler
{
    public async Task<int> StartNewAcademicYearAsync(int previousYear, int newYear, CancellationToken cancellationToken = default)
    {
        var count = await db.FlagAllStudentsForReselectionAsync(clock.GetUtcNow(), cancellationToken);
        LogNewAcademicYear(previousYear, newYear, count);
        return count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Nouvelle année universitaire {PreviousYear} → {NewYear} : {Count} étudiant(s) doivent rechoisir leur classe.")]
    private partial void LogNewAcademicYear(int previousYear, int newYear, int count);
}

internal static class StudentGroupQueries
{
    /// <summary>« Nouvelle année universitaire » : tous les étudiants (et délégués) doivent rechoisir leur classe.</summary>
    public static Task<int> FlagAllStudentsForReselectionAsync(this IIdentityDbContext db, DateTimeOffset now, CancellationToken cancellationToken) =>
        db.Users
            .Where(u => u.Role == UserRole.Etudiant || u.Role == UserRole.Delegue)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.MustReselectGroup, true).SetProperty(u => u.UpdatedAt, now), cancellationToken);
}
