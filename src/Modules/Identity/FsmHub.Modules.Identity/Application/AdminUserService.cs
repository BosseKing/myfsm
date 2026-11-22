using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

/// <summary>
/// Chiffres des comptes pour le tableau de bord. UnverifiedStudents : étudiants actifs pas encore vérifiés.
/// NewThisWeek : comptes créés ces 7 derniers jours.
/// </summary>
public sealed record AccountStatsResponse(
    int Total, int Students, int Delegates, int Teachers, int Admins, int VerifiedStudents, int UnverifiedStudents,
    int Suspended, int PendingInvitations, int NewThisWeek, int MustReselectGroup);

public sealed record AdminUserQuery(string? Search, UserRole? Role, UserStatus? Status, bool? Verified, Guid? GroupId, int Page = 1, int PageSize = 20);

internal sealed class AdminUserService(
    IIdentityDbContext db,
    IGroupLookup groups,
    SessionService sessions,
    FsmHub.Modules.Notifications.Contracts.INotifier notifier,
    TimeProvider clock)
{
    public async Task<AdminUserPageResponse> ListAsync(AdminUserQuery query, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim().Replace("%", "\\%").Replace("_", "\\_")}%";
            users = users.Where(u =>
                EF.Functions.ILike(u.Email, pattern) || EF.Functions.ILike(u.FirstName, pattern)
                || EF.Functions.ILike(u.LastName, pattern) || (u.UniversityEmail != null && EF.Functions.ILike(u.UniversityEmail, pattern)));
        }

        if (query.Role is { } role) users = users.Where(u => u.Role == role);
        if (query.Status is { } status) users = users.Where(u => u.Status == status);
        if (query.Verified is { } verified) users = users.Where(u => (u.VerifiedAt != null) == verified);
        if (query.GroupId is { } groupId) users = users.Where(u => u.GroupId == groupId);

        var total = await users.CountAsync(cancellationToken);
        var items = await users
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ThenBy(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        var groupInfos = await groups.FindManyAsync(items.Where(u => u.GroupId.HasValue).Select(u => u.GroupId!.Value), cancellationToken);
        var responses = items
            .Select(u => u.ToAdminUser(u.GroupId is { } g ? groupInfos.GetValueOrDefault(g) : null))
            .ToList();

        return new AdminUserPageResponse(responses, page, pageSize, total);
    }

    public async Task<AccountStatsResponse> StatsAsync(CancellationToken cancellationToken)
    {
        var weekAgo = clock.GetUtcNow().AddDays(-7);
        var rows = await db.Users.AsNoTracking()
            .GroupBy(u => new { u.Role, u.Status, Verified = u.VerifiedAt != null, New = u.CreatedAt >= weekAgo, u.MustReselectGroup })
            .Select(g => new { g.Key.Role, g.Key.Status, g.Key.Verified, g.Key.New, g.Key.MustReselectGroup, Count = g.Count() })
            .ToListAsync(cancellationToken);
        bool IsStudent(UserRole r) => r is UserRole.Etudiant or UserRole.Delegue;
        return new AccountStatsResponse(
            rows.Sum(r => r.Count),
            rows.Where(r => IsStudent(r.Role)).Sum(r => r.Count),
            rows.Where(r => r.Role == UserRole.Delegue).Sum(r => r.Count),
            rows.Where(r => r.Role == UserRole.Enseignant).Sum(r => r.Count),
            rows.Where(r => r.Role == UserRole.Admin).Sum(r => r.Count),
            rows.Where(r => IsStudent(r.Role) && r.Verified).Sum(r => r.Count),
            rows.Where(r => IsStudent(r.Role) && !r.Verified && r.Status == UserStatus.Active).Sum(r => r.Count),
            rows.Where(r => r.Status == UserStatus.Suspended).Sum(r => r.Count),
            rows.Where(r => r.Status == UserStatus.PendingInvitation).Sum(r => r.Count),
            rows.Where(r => r.New).Sum(r => r.Count),
            rows.Where(r => r.MustReselectGroup && r.Status == UserStatus.Active).Sum(r => r.Count));
    }

    public async Task<Result> ChangeRoleAsync(Guid userId, UserRole role, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var changed = user.ChangeRole(role, clock.GetUtcNow());
        if (!changed.IsSuccess)
        {
            return changed;
        }

        // Le nouveau rôle apparaît dans le JWT au prochain refresh (≤ 15 min).
        await db.SaveChangesAsync(cancellationToken);
        await AccountNotifications.RoleChangedAsync(notifier, userId, role, cancellationToken);
        return Result.Success();
    }

    public async Task<Result> SuspendAsync(Guid adminId, Guid userId, CancellationToken cancellationToken)
    {
        if (adminId == userId)
        {
            return IdentityErrors.CannotSuspendSelf;
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        user.Suspend(clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await sessions.RevokeAllAsync(userId, "account_suspended", cancellationToken);
        return Result.Success();
    }

    public async Task<Result> ReactivateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        user.Reactivate(clock.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>Un admin peut valider n'importe quel étudiant.</summary>
    public async Task<Result<AdminUserResponse>> VerifyStudentAsync(Guid adminId, Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var verified = user.VerifyManually(VerificationMethod.Admin, adminId, clock.GetUtcNow());
        if (!verified.IsSuccess)
        {
            return verified.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        await AccountNotifications.VerifiedAsync(notifier, userId, adminId, cancellationToken);
        var group = user.GroupId is { } g ? await groups.FindAsync(g, cancellationToken) : null;
        return user.ToAdminUser(group);
    }

    /// <summary>Retire la vérification (validation faite par erreur) ; sessions révoquées pour appliquer le changement aussitôt.</summary>
    public async Task<Result<AdminUserResponse>> RevokeVerificationAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var wasVerified = user.IsVerified;
        var revoked = user.RevokeVerification(clock.GetUtcNow());
        if (!revoked.IsSuccess)
        {
            return revoked.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        if (wasVerified)
        {
            await sessions.RevokeAllAsync(userId, "verification_revoked", cancellationToken);
        }

        var group = user.GroupId is { } g ? await groups.FindAsync(g, cancellationToken) : null;
        return user.ToAdminUser(group);
    }

    /// <summary>Nouvelle année universitaire : tous les étudiants doivent rechoisir leur classe.</summary>
    public async Task<AcademicYearResetResponse> StartNewAcademicYearAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var affected = await db.FlagAllStudentsForReselectionAsync(now, cancellationToken);
        await AccountNotifications.MustReselectAsync(notifier, db, now, cancellationToken);
        return new AcademicYearResetResponse(affected);
    }
}
