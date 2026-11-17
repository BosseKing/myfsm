namespace FsmHub.Modules.Groups.Domain;

/// <param name="Removed">Classe disparue de la liste EduPage.</param>
/// <param name="Replacement">Remplaçante unique (même nom normalisé), ou null s'il n'y en a pas (ou plusieurs).</param>
public sealed record GroupReplacementMatch(StudentGroup Removed, StudentGroup? Replacement);

/// <summary>
/// Au sein d'une MÊME année EduPage (ex : passage S1 → S2), EduPage peut supprimer une classe et en
/// créer une nouvelle (nouvel identifiant) portant le même nom. On rattache alors les étudiants à la
/// nouvelle classe. Correspondance stricte : même nom normalisé (casse, espaces, tirets ignorés) et
/// un seul candidat ; sinon les étudiants devront rechoisir leur classe.
/// </summary>
public static class GroupReplacementMatcher
{
    public static IReadOnlyList<GroupReplacementMatch> Match(IEnumerable<StudentGroup> removed, IEnumerable<StudentGroup> activeAfterImport)
    {
        var candidates = activeAfterImport
            .Where(g => g.IsActive)
            .GroupBy(g => GroupNameParser.Normalize(g.FullName))
            .ToDictionary(g => g.Key, g => g.ToList());

        return removed
            .Select(old =>
            {
                var matches = candidates.TryGetValue(GroupNameParser.Normalize(old.FullName), out var list)
                    ? list.Where(g => g.Id != old.Id).ToList()
                    : [];
                return new GroupReplacementMatch(old, matches.Count == 1 ? matches[0] : null);
            })
            .ToList();
    }
}
