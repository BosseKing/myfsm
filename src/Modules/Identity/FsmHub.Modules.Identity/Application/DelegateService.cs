using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

/// <summary>
/// Actions d'un délégué. La classe est TOUJOURS lue en base à partir de l'identité du délégué
/// (jamais d'un paramètre de requête ni du JWT, qui peut dater de 15 min).
/// </summary>
internal sealed class DelegateService(IIdentityDbContext db, FsmHub.Modules.Notifications.Contracts.INotifier notifier, TimeProvider clock)
{
    public async Task<IReadOnlyList<ClassmateResponse>> ListClassmatesAsync(Guid delegateId, bool? verified, CancellationToken cancellationToken)
    {
        var groupId = await GetDelegateGroupIdAsync(delegateId, cancellationToken);
        if (groupId is null)
        {
            return [];
        }

        var query = ClassmatesOf(delegateId, groupId.Value).AsNoTracking();
        if (verified is { } v)
        {
            query = query.Where(u => (u.VerifiedAt != null) == v);
        }

        var users = await query.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ToListAsync(cancellationToken);
        return users.Select(u => u.ToClassmate()).ToList();
    }

    public async Task<Result<ClassmateResponse>> VerifyClassmateAsync(Guid delegateId, Guid studentId, CancellationToken cancellationToken)
    {
        var groupId = await GetDelegateGroupIdAsync(delegateId, cancellationToken);
        if (groupId is null)
        {
            return IdentityErrors.StudentNotFound;
        }

        // 404 (et non 403) pour un étudiant d'une autre classe : on ne révèle pas son existence.
        var student = await ClassmatesOf(delegateId, groupId.Value).FirstOrDefaultAsync(u => u.Id == studentId, cancellationToken);
        if (student is null)
        {
            return IdentityErrors.StudentNotFound;
        }

        var verified = student.VerifyManually(VerificationMethod.Delegate, delegateId, clock.GetUtcNow());
        if (!verified.IsSuccess)
        {
            return verified.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        await AccountNotifications.VerifiedAsync(notifier, student.Id, delegateId, cancellationToken);
        return student.ToClassmate();
    }

    /// <summary>Classe du délégué, s'il est bien délégué, actif, vérifié et à jour de sa classe.</summary>
    private Task<Guid?> GetDelegateGroupIdAsync(Guid delegateId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == delegateId
                && u.Role == UserRole.Delegue
                && u.Status == UserStatus.Active
                && u.VerifiedAt != null
                && !u.MustReselectGroup)
            .Select(u => u.GroupId)
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<User> ClassmatesOf(Guid delegateId, Guid groupId) =>
        db.Users.Where(u => u.GroupId == groupId
            && u.Id != delegateId
            && (u.Role == UserRole.Etudiant || u.Role == UserRole.Delegue));
}
