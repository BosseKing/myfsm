using FsmHub.Modules.Groups.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Groups.Application;

/// <summary>Classes actives en cascade filière → niveau → TD → TP (formulaire d'inscription).</summary>
public sealed record GroupTreeResponse(IReadOnlyList<GroupTreeProgram> Programs, IReadOnlyList<GroupTreeLeaf> Unclassified);

public sealed record GroupTreeProgram(string Program, IReadOnlyList<GroupTreeLevel> Levels);

public sealed record GroupTreeLevel(int Level, IReadOnlyList<GroupTreeTd> Tds);

/// <summary>
/// Td est null pour une classe sans TD (ex : MPITC1). Section (A, B, C…) est indicative :
/// les numéros de TD sont uniques au sein d'un niveau, toutes sections confondues.
/// </summary>
public sealed record GroupTreeTd(int? Td, string? Section, IReadOnlyList<GroupTreeTp> Tps);

/// <summary>Feuille sélectionnable. Tp est null pour une classe sans TP.</summary>
public sealed record GroupTreeTp(int? Tp, Guid GroupId, string FullName, string? DisplayName);

/// <summary>Classe dont le nom ne respecte pas le format : proposée à part.</summary>
public sealed record GroupTreeLeaf(Guid GroupId, string FullName, string? DisplayName);

internal sealed class GroupTreeService(IGroupsDbContext db)
{
    public async Task<GroupTreeResponse> GetTreeAsync(CancellationToken cancellationToken)
    {
        var groups = await db.Groups.AsNoTracking().Where(g => g.IsActive).ToListAsync(cancellationToken);
        return Build(groups);
    }

    internal static GroupTreeResponse Build(IEnumerable<StudentGroup> groups)
    {
        var list = groups.ToList();

        var programs = list
            .Where(g => g.IsParsed)
            .GroupBy(g => g.Program!)
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => new GroupTreeProgram(
                p.Key,
                p.GroupBy(g => g.Level!.Value).OrderBy(l => l.Key).Select(l => new GroupTreeLevel(
                    l.Key,
                    l.GroupBy(g => g.Td).OrderBy(t => t.Key ?? -1).Select(t => new GroupTreeTd(
                        t.Key,
                        t.Select(g => g.Section).FirstOrDefault(s => s is not null),
                        t.OrderBy(g => g.Tp ?? -1).ThenBy(g => g.FullName, StringComparer.Ordinal)
                            .Select(g => new GroupTreeTp(g.Tp, g.Id, g.FullName, g.DisplayName)).ToList()))
                    .ToList()))
                .ToList()))
            .ToList();

        var unclassified = list
            .Where(g => !g.IsParsed)
            .OrderBy(g => g.FullName, StringComparer.Ordinal)
            .Select(g => new GroupTreeLeaf(g.Id, g.FullName, g.DisplayName))
            .ToList();

        return new GroupTreeResponse(programs, unclassified);
    }
}
