namespace FsmHub.Modules.Identity.Contracts;

/// <summary>
/// Résumé public d'un utilisateur, pour les autres modules (auteur d'une annonce, etc.).
/// IsActive : faux pour un compte suspendu (il disparaît des listes, ses rôles sont conservés).<br/>
/// VerifiedAt : date de vérification (limite « vérifié depuis moins de 24 h »).<br/>
/// HideFromSearch : « Ne pas apparaître dans les recherches » (aussi retiré des suggestions).
/// </summary>
public sealed record UserSummary(
    Guid Id, string FirstName, string LastName, string Role, bool IsVerified, Guid? GroupId, bool IsActive = true,
    DateTimeOffset? VerifiedAt = null, bool HideFromSearch = false);

/// <summary>
/// Recherche de personnes par le nom (sans accents ni casse, tolérante aux fautes de frappe), parmi les comptes
/// vérifiés, actifs, hors administration et hors « Ne pas apparaître dans les recherches ».
/// Excluded : comptes à écarter (blocages, soi-même). Preferred / PreferredGroupId : remontés en tête (connexions, classe).
/// </summary>
public sealed record PeopleSearchQuery(
    string Text, IReadOnlyCollection<Guid> Excluded, IReadOnlyCollection<Guid> Preferred, Guid? PreferredGroupId, int Skip, int Take);

public interface IUserDirectory
{
    Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comptes vérifiés et actifs dont le prénom ou le nom correspond, hors comptes qui ont choisi
    /// « Ne pas apparaître dans les recherches ». Au plus <paramref name="take"/> résultats.
    /// </summary>
    Task<IReadOnlyList<UserSummary>> SearchAsync(string text, int take, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserSummary>> SearchPeopleAsync(PeopleSearchQuery query, CancellationToken cancellationToken = default);

    /// <summary>Nombre de personnes trouvées, plafonné à <paramref name="cap"/>.</summary>
    Task<int> CountPeopleAsync(PeopleSearchQuery query, int cap, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comptes vérifiés et actifs, par identifiant croissant (notifications par lots) : étudiants des classes
    /// <paramref name="groupIds"/> (null : tous les étudiants), plus les enseignants si <paramref name="includeTeachers"/>.
    /// </summary>
    Task<IReadOnlyList<Guid>> PageMemberIdsAsync(IReadOnlyCollection<Guid>? groupIds, bool includeTeachers, Guid? after, int take, CancellationToken cancellationToken = default);

    /// <summary>Administration, plus les délégués vérifiés de la filière et du niveau donnés (s'ils sont renseignés).</summary>
    Task<IReadOnlyList<Guid>> ModeratorIdsAsync(string? program, int? level, CancellationToken cancellationToken = default);

    /// <summary>Comptes vérifiés, actifs et visibles dans les recherches de ces classes (suggestions de connexions).</summary>
    Task<IReadOnlyList<UserSummary>> ListInGroupsAsync(IReadOnlyCollection<Guid> groupIds, int take, CancellationToken cancellationToken = default);
}
