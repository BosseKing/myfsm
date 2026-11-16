using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Application;

public sealed record AdminUserQuery(string? Search, UserRole? Role, UserStatus? Status, bool? Verified, Guid? GroupId, int Page = 1, int PageSize = 20);

internal sealed class AdminUserService(
    IIdentityDbContext db,
    IGroupLookup groups,
    SessionService sessions,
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
        var group = user.GroupId is { } g ? await groups.FindAsync(g, cancellationToken) : null;
        return user.ToAdminUser(group);
    }

    /// <summary>Nouvelle année universitaire : tous les étudiants doivent rechoisir leur classe.</summary>
    public async Task<AcademicYearResetResponse> StartNewAcademicYearAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var affected = await db.Users
            .Where(u => u.Role == UserRole.Etudiant || u.Role == UserRole.Delegue)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.MustReselectGroup, true).SetProperty(u => u.UpdatedAt, now),
                cancellationToken);
        return new AcademicYearResetResponse(affected);
    }
}
