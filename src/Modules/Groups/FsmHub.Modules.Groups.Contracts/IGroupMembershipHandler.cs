namespace FsmHub.Modules.Groups.Contracts;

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
}
