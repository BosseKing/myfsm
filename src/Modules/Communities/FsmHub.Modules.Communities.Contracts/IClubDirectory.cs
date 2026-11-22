namespace FsmHub.Modules.Communities.Contracts;

/// <summary>Participation confirmée à un club actif (section « Clubs » d'un profil). ImageUrl : signée, 30 minutes.</summary>
public sealed record MemberClub(Guid ClubId, string Name, string Slug, string? ImageUrl, string? Position);

/// <summary>Membre confirmé d'un club dont je suis aussi membre (suggestions de connexions).</summary>
public sealed record ClubFellow(Guid UserId, string ClubName);

/// <summary>Clubs d'un compte. Les groupes ne sont jamais exposés : ils ne s'affichent pas sur un profil.</summary>
public interface IClubDirectory
{
    Task<IReadOnlyList<MemberClub>> ConfirmedClubsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClubFellow>> FellowMembersAsync(Guid userId, int take, CancellationToken cancellationToken = default);
}
