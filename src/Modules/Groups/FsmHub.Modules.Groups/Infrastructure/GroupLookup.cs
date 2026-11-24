using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Groups.Infrastructure;

internal sealed class GroupLookup(GroupsDbContext db, IOptions<GroupsOptions> options) : IGroupLookup
{
    // Service limité à la requête HTTP : une classe déjà lue dans la même requête n'est pas relue.
    private readonly Dictionary<Guid, GroupInfo?> _seen = [];

    public async Task<GroupInfo?> FindAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        if (_seen.TryGetValue(groupId, out var known))
        {
            return known;
        }

        var group = await db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new { g.Id, g.FullName, g.IsActive, g.EdupageId, g.Program, g.Level, g.Section, g.Td })
            .FirstOrDefaultAsync(cancellationToken);
        return _seen[groupId] = group is null ? null : ToInfo(group.Id, group.FullName, group.IsActive, group.EdupageId, group.Program, group.Level, group.Section, group.Td);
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
            .Select(g => new { g.Id, g.FullName, g.IsActive, g.EdupageId, g.Program, g.Level, g.Section, g.Td })
            .ToListAsync(cancellationToken);
        return groups.ToDictionary(g => g.Id, g => ToInfo(g.Id, g.FullName, g.IsActive, g.EdupageId, g.Program, g.Level, g.Section, g.Td));
    }

    public async Task<IReadOnlyList<string>> FindEdupageIdsAsync(string program, int level, CancellationToken cancellationToken = default) =>
        await db.Groups.AsNoTracking()
            .Where(g => g.IsActive && g.Program == program && g.Level == level)
            .Select(g => g.EdupageId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GroupInfo>> ListSelectableAsync(CancellationToken cancellationToken = default)
    {
        var groups = await db.Groups.AsNoTracking()
            .Where(g => g.IsActive)
            .Select(g => new { g.Id, g.FullName, g.IsActive, g.EdupageId, g.Program, g.Level, g.Section, g.Td })
            .ToListAsync(cancellationToken);
        return groups
            .Select(g => ToInfo(g.Id, g.FullName, g.IsActive, g.EdupageId, g.Program, g.Level, g.Section, g.Td))
            .Where(g => g.IsSelectable)
            .ToList();
    }

    private GroupInfo ToInfo(Guid id, string fullName, bool isActive, string edupageId, string? program, int? level, string? section, int? td) =>
        new(id, fullName, isActive, isActive && !options.Value.IsExcluded(fullName), edupageId, program, level, section, td);
}
