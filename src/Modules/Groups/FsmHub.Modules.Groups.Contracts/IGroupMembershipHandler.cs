namespace FsmHub.Modules.Groups.Contracts;

/// <summary>Classe disparue d'EduPage remplacée par une nouvelle classe de même nom normalisé (même année).</summary>
public sealed record GroupReplacement(Guid OldGroupId, string OldName, Guid NewGroupId, string NewName);

/// <summary>Classe disparue d'EduPage sans remplaçant unique (même année).</summary>
public sealed record RemovedGroup(Guid GroupId, string Name);

public sealed record GroupMembershipOutcome(int StudentsReassigned, int StudentsFlaggedForReselection);

/// <summary>
/// Appelé par le module Groups APRÈS l'enregistrement d'une synchronisation qui a passé le
/// garde-fou, pour mettre à jour le rattachement des étudiants (implémenté par Identity).
/// Groups ne dépend ainsi pas d'Identity.
/// </summary>
public interface IGroupMembershipHandler
{
    /// <summary>
    /// Nouvelle année universitaire EduPage détectée : tous les étudiants doivent rechoisir leur classe.
    /// Retourne le nombre d'étudiants concernés.
    /// </summary>
    Task<int> StartNewAcademicYearAsync(int previousYear, int newYear, CancellationToken cancellationToken = default);

    /// <summary>
    /// Même année (ex : S1 → S2) : rattache les étudiants des classes remplacées à leur nouvelle classe,
    /// et oblige ceux des classes disparues sans remplaçant à rechoisir leur classe.
    /// </summary>
    Task<GroupMembershipOutcome> ApplyGroupChangesAsync(
        IReadOnlyList<GroupReplacement> replacements,
        IReadOnlyList<RemovedGroup> removedWithoutReplacement,
        CancellationToken cancellationToken = default);
}
