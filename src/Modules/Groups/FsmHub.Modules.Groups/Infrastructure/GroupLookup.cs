using FsmHub.Modules.Groups.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Groups.Infrastructure;

internal sealed class GroupLookup(GroupsDbContext db) : IGroupLookup
{
    public Task<GroupInfo?> FindAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new GroupInfo(g.Id, g.FullName, g.IsActive))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, GroupInfo>> FindManyAsync(IEnumerable<Guid> groupIds, CancellationToken cancellationToken = default)
    {
        var ids = groupIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, GroupInfo>();
        }

        return await db.Groups.AsNoTracking()
            .Where(g => ids.Contains(g.Id))
            .Select(g => new GroupInfo(g.Id, g.FullName, g.IsActive))
            .ToDictionaryAsync(g => g.Id, cancellationToken);
    }
}
