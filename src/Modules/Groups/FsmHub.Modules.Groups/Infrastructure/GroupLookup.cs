using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Groups.Infrastructure;

internal sealed class GroupLookup(GroupsDbContext db, IOptions<GroupsOptions> options) : IGroupLookup
{
    public async Task<GroupInfo?> FindAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        var group = await db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new { g.Id, g.FullName, g.IsActive, g.EdupageId })
            .FirstOrDefaultAsync(cancellationToken);
        return group is null ? null : ToInfo(group.Id, group.FullName, group.IsActive, group.EdupageId);
    }

    public async Task<IReadOnlyDictionary<Guid, GroupInfo>> FindManyAsync(IEnumerable<Guid> groupIds, CancellationToken cancellationToken = default)
    {
        var ids = groupIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, GroupInfo>();
        }

        var groups = await db.Groups.AsNoTracking()
            .Where(g => ids.Contains(g.Id))
            .Select(g => new { g.Id, g.FullName, g.IsActive, g.EdupageId })
            .ToListAsync(cancellationToken);
        return groups.ToDictionary(g => g.Id, g => ToInfo(g.Id, g.FullName, g.IsActive, g.EdupageId));
    }

    private GroupInfo ToInfo(Guid id, string fullName, bool isActive, string edupageId) =>
        new(id, fullName, isActive, isActive && !options.Value.IsExcluded(fullName), edupageId);
}
