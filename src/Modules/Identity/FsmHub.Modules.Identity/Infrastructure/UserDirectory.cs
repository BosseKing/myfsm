using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Infrastructure;

internal sealed class UserDirectory(IdentityDbContext db) : IUserDirectory
{
    public Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        return await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }
}
