using FsmHub.Modules.Groups.Domain;

namespace FsmHub.Modules.Groups.Application;

public sealed class GroupsOptions
{
    public const string Section = "Groups";

    /// <summary>
    /// Noms de classes EduPage qui ne sont pas des classes d'étudiants (ex : RECHERCHE) : conservées
    /// en base et synchronisées, mais absentes de /api/groups/tree et non sélectionnables.
    /// Comparaison sur le nom normalisé (casse, espaces et tirets ignorés).
    /// </summary>
    public List<string> ExcludedNames { get; set; } = [];

    public bool IsExcluded(string fullName)
    {
        var normalized = GroupNameParser.Normalize(fullName);
        return ExcludedNames.Any(n => GroupNameParser.Normalize(n) == normalized);
    }
}
