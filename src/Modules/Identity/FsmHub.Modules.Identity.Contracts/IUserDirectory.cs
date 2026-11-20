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

public interface IUserDirectory
{
    Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comptes vérifiés et actifs dont le prénom ou le nom correspond, hors comptes qui ont choisi
    /// « Ne pas apparaître dans les recherches ». Au plus <paramref name="take"/> résultats.
    /// </summary>
    Task<IReadOnlyList<UserSummary>> SearchAsync(string text, int take, CancellationToken cancellationToken = default);

    /// <summary>Comptes vérifiés, actifs et visibles dans les recherches de ces classes (suggestions de connexions).</summary>
    Task<IReadOnlyList<UserSummary>> ListInGroupsAsync(IReadOnlyCollection<Guid> groupIds, int take, CancellationToken cancellationToken = default);
}
