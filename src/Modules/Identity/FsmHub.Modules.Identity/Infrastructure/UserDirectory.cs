using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using FsmHub.Modules.Identity.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Infrastructure;

internal sealed class UserDirectory(IdentityDbContext db) : IUserDirectory
{
    public Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId, u.Status == UserStatus.Active, u.VerifiedAt, u.HideFromSearch))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        return await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId, u.Status == UserStatus.Active, u.VerifiedAt, u.HideFromSearch))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }

    public async Task<IReadOnlyList<UserSummary>> SearchAsync(string text, int take, CancellationToken cancellationToken = default)
    {
        var words = text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(3)
            .Select(w => $"%{w.Replace("%", "\\%").Replace("_", "\\_")}%").ToList();
        var query = db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active && u.VerifiedAt != null && !u.HideFromSearch);
        foreach (var w in words)
        {
            query = query.Where(u => EF.Functions.ILike(u.FirstName, w) || EF.Functions.ILike(u.LastName, w));
        }

        return await query.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).Take(take)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), true, u.GroupId, true, u.VerifiedAt, false))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UserSummary>> ListInGroupsAsync(IReadOnlyCollection<Guid> groupIds, int take, CancellationToken cancellationToken = default)
    {
        if (groupIds.Count == 0)
        {
            return [];
        }

        var ids = groupIds.ToList();
        return await db.Users.AsNoTracking()
            .Where(u => u.Status == UserStatus.Active && u.VerifiedAt != null && !u.HideFromSearch && u.GroupId != null && ids.Contains(u.GroupId.Value))
            .OrderByDescending(u => u.LastLoginAt).Take(take)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), true, u.GroupId, true, u.VerifiedAt, false))
            .ToListAsync(cancellationToken);
    }
}
