namespace FsmHub.Modules.Identity.Contracts;

/// <summary>Résumé public d'un utilisateur, pour les autres modules (auteur d'une annonce, etc.).</summary>
public sealed record UserSummary(Guid Id, string FirstName, string LastName, string Role, bool IsVerified, Guid? GroupId);

public interface IUserDirectory
{
    Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);
}
