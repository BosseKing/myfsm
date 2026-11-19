namespace FsmHub.Modules.Groups.Contracts;

/// <param name="Id">Identifiant de la classe.</param>
/// <param name="FullName">Nom court EduPage.</param>
/// <param name="IsActive">Présente dans le dernier import EduPage.</param>
/// <param name="IsSelectable">Active ET classe d'étudiants (pas dans Groups:ExcludedNames, ex : RECHERCHE).</param>
/// <param name="EdupageId">Identifiant de la classe dans l'emploi du temps EduPage (ex : « -1111 »).</param>
/// <param name="Program">Filière (ex : LSI), null si le nom de la classe n'a pas pu être découpé.</param>
/// <param name="Level">Niveau (1, 2, 3…), null si inconnu.</param>
/// <param name="Section">Section (A, B…) ou parcours (info, maths), null s'il n'y en a pas.</param>
/// <param name="Td">Groupe de TD (unique dans un niveau), null s'il n'y en a pas.</param>
public sealed record GroupInfo(
    Guid Id, string FullName, bool IsActive, bool IsSelectable, string EdupageId,
    string? Program = null, int? Level = null, string? Section = null, int? Td = null);

/// <summary>Accès en lecture aux classes, utilisable par les autres modules.</summary>
public interface IGroupLookup
{
    Task<GroupInfo?> FindAsync(Guid groupId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, GroupInfo>> FindManyAsync(IEnumerable<Guid> groupIds, CancellationToken cancellationToken = default);

    /// <summary>Identifiants EduPage des classes actives d'une filière et d'un niveau (ex : toutes les classes de LSI 1).</summary>
    Task<IReadOnlyList<string>> FindEdupageIdsAsync(string program, int level, CancellationToken cancellationToken = default);

    /// <summary>Classes sélectionnables (actives, classes d'étudiants), avec leur découpage.</summary>
    Task<IReadOnlyList<GroupInfo>> ListSelectableAsync(CancellationToken cancellationToken = default);
}
