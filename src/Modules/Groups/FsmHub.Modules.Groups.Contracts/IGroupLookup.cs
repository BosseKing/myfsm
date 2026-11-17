namespace FsmHub.Modules.Groups.Contracts;

/// <param name="Id">Identifiant de la classe.</param>
/// <param name="FullName">Nom court EduPage.</param>
/// <param name="IsActive">Présente dans le dernier import EduPage.</param>
/// <param name="IsSelectable">Active ET classe d'étudiants (pas dans Groups:ExcludedNames, ex : RECHERCHE).</param>
/// <param name="EdupageId">Identifiant de la classe dans l'emploi du temps EduPage (ex : « -1111 »).</param>
public sealed record GroupInfo(Guid Id, string FullName, bool IsActive, bool IsSelectable, string EdupageId);

/// <summary>Accès en lecture aux classes, utilisable par les autres modules.</summary>
public interface IGroupLookup
{
    Task<GroupInfo?> FindAsync(Guid groupId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, GroupInfo>> FindManyAsync(IEnumerable<Guid> groupIds, CancellationToken cancellationToken = default);
}
