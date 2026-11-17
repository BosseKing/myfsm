using FsmHub.Modules.Groups.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Groups.Application;

/// <summary>Classes actives en cascade filière → niveau → TD → TP (formulaire d'inscription).</summary>
public sealed record GroupTreeResponse(IReadOnlyList<GroupTreeProgram> Programs, IReadOnlyList<GroupTreeLeaf> Unclassified);

/// <summary>Program : code EduPage (LEEA) ; Name : nom complet affiché ; Category : type de diplôme.</summary>
public sealed record GroupTreeProgram(
    string Program, string Name, ProgramCategory Category, IReadOnlyList<GroupTreeLevel> Levels);

public sealed record GroupTreeLevel(int Level, IReadOnlyList<GroupTreeTd> Tds);

/// <summary>
/// Td est null pour une classe sans TD (ex : MPITC1). Section : A, B, C… ou parcours (info, maths) ;
/// les numéros de TD sont uniques au sein d'un niveau, toutes sections confondues.
/// </summary>
public sealed record GroupTreeTd(int? Td, string? Section, IReadOnlyList<GroupTreeTp> Tps);

/// <summary>Feuille sélectionnable. Tp est null pour une classe sans TP.</summary>
public sealed record GroupTreeTp(int? Tp, Guid GroupId, string FullName, string? DisplayName);

/// <summary>Classe dont le nom ne respecte pas le format : proposée à part.</summary>
public sealed record GroupTreeLeaf(Guid GroupId, string FullName, string? DisplayName);

internal sealed class GroupTreeService(IGroupsDbContext db, IOptions<GroupsOptions> options)
{
    public async Task<GroupTreeResponse> GetTreeAsync(CancellationToken cancellationToken)
    {
        var groups = await db.Groups.AsNoTracking().Where(g => g.IsActive).ToListAsync(cancellationToken);
        return Build(groups, options.Value.IsExcluded);
    }

    /// <param name="groups">Classes actives.</param>
    /// <param name="isExcluded">Noms exclus (ex : RECHERCHE) : pas des classes d'étudiants.</param>
    internal static GroupTreeResponse Build(IEnumerable<StudentGroup> groups, Func<string, bool>? isExcluded = null)
    {
        var list = groups.Where(g => isExcluded is null || !isExcluded(g.FullName)).ToList();

        var programs = list
            .Where(g => g.IsParsed)
            .GroupBy(g => g.Program!)
            .OrderBy(p => ProgramCatalog.CategoryOf(p.Key))
            .ThenBy(p => ProgramCatalog.NameOf(p.Key), StringComparer.OrdinalIgnoreCase)
            .Select(p => new GroupTreeProgram(
                p.Key,
                ProgramCatalog.NameOf(p.Key),
                ProgramCatalog.CategoryOf(p.Key),
                p.GroupBy(g => g.Level!.Value).OrderBy(l => l.Key).Select(l => new GroupTreeLevel(
                    l.Key,
                    // Un nœud par (TD, section) : sépare les parcours sans TD (MPSD1 info / maths).
                    l.GroupBy(g => (g.Td, g.Section))
                    .OrderBy(t => t.Key.Td ?? -1).ThenBy(t => t.Key.Section, StringComparer.Ordinal)
                    .Select(t => new GroupTreeTd(
                        t.Key.Td,
                        t.Key.Section,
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
