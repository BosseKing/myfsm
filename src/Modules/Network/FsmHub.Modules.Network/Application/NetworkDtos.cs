using System.ComponentModel.DataAnnotations;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using FsmHub.Modules.Resources.Contracts;

namespace FsmHub.Modules.Network.Application;

/// <summary>Erreur métier renvoyée en Problem Details (code stable).</summary>
internal class NetworkException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>L'appelant, relu en base à chaque requête : un compte suspendu ou non vérifié perd l'accès immédiatement.</summary>
internal sealed record NetworkCaller(Guid UserId, string Role, string FirstName, string LastName, DateTimeOffset? VerifiedAt, string? Program, int? Level)
{
    public bool IsAdmin => Role == "Admin";
    public string Name => $"{FirstName} {LastName}".Trim();
}

// ======================= Personnes et profils =======================

/// <summary>Relation entre le lecteur et un profil.</summary>
public enum Relation
{
    Moi,
    Aucune,
    Connecte,
    DemandeEnvoyee,
    DemandeRecue,
}

/// <summary>
/// Personne dans une liste. Handle / AvatarUrl : null pour un compte bloqué (aucun lien vers son profil) ou sans photo.
/// ClassLabel : filière et niveau, jamais la classe exacte.
/// </summary>
public sealed record PersonCard(Guid UserId, string Name, string Role, string? Handle, string? AvatarUrl, string? ClassLabel);

/// <summary>Réglages de confidentialité (visibles seulement par le titulaire du profil).</summary>
public sealed record ProfilePrivacy(RequestPolicy RequestPolicy, ConnectionsVisibility ConnectionsVisibility);

/// <summary>Publication suspendue par l'administration (visible par le titulaire du profil et l'administration).</summary>
public sealed record PostingBanDto(DateTimeOffset Until, string? Reason);

/// <summary>
/// Profil public.<br/>
/// ClassLabel : filière et niveau (la classe exacte reste privée).<br/>
/// AvatarUrl : 400 px ; AvatarSmallUrl : 96 px ; BannerUrl : 1 500×500 ; BannerSmallUrl : 600×200 (null : initiales / fond uni).<br/>
/// RequestId : demande en cours (envoyée ou reçue).<br/>
/// CanRequest / CannotRequestReason : « Se connecter » possible, sinon pourquoi (policy, cooldown, limit).<br/>
/// ConnectionCount : null si la liste des connexions est cachée au lecteur.<br/>
/// Mutual : quelques connexions en commun (vide si la personne a choisi « Moi seul » : seul le nombre est donné).<br/>
/// Privacy / PostingBan : seulement sur mon propre profil.
/// </summary>
public sealed record ProfileView(
    Guid UserId,
    string Handle,
    string FirstName,
    string LastName,
    string Role,
    string? ClassLabel,
    string? Bio,
    IReadOnlyList<string> Tags,
    string? LinkedIn,
    string? GitHub,
    string? Website,
    string? AvatarUrl,
    string? AvatarSmallUrl,
    string? BannerUrl,
    string? BannerSmallUrl,
    Relation Relation,
    Guid? RequestId,
    bool CanRequest,
    string? CannotRequestReason,
    DateTimeOffset? CooldownUntil,
    bool CanSeeConnections,
    int? ConnectionCount,
    int MutualCount,
    IReadOnlyList<PersonCard> Mutual,
    IReadOnlyList<MemberClub> Clubs,
    int ResourceCount,
    int PostCount,
    bool ReportedByMe,
    ProfilePrivacy? Privacy,
    PostingBanDto? PostingBan);

/// <summary>Bio (300 caractères), compétences (15 au plus), liens https (LinkedIn et GitHub sur leur domaine).</summary>
public sealed record ProfileRequest(
    [property: MaxLength(NetworkLimits.BioMax)] string? Bio,
    IReadOnlyList<string>? Tags,
    string? LinkedIn,
    string? GitHub,
    string? Website);

public sealed record PrivacyRequest(RequestPolicy RequestPolicy, ConnectionsVisibility ConnectionsVisibility);

public sealed record ProfilePostsPage(IReadOnlyList<NetworkPost> Items, DateTimeOffset? NextCursor);

public sealed record ProfileResources(IReadOnlyList<SharedResource> Items, int Total);

// ======================= Connexions =======================

public sealed record ConnectionDto(PersonCard Person, DateTimeOffset ConnectedAt);

public enum RequestDirection
{
    Recues,
    Envoyees,
}

public sealed record RequestDto(Guid Id, PersonCard Person, string? Message, DateTimeOffset CreatedAt, RequestStatus Status);

/// <summary>Message : petit mot facultatif (200 caractères).</summary>
public sealed record SendRequest(Guid UserId, [property: MaxLength(NetworkLimits.MessageMax)] string? Message);

/// <summary>Connected : la personne m'avait déjà envoyé une demande, la connexion est faite (demandes croisées).</summary>
public sealed record SendResult(Guid? RequestId, bool Connected);

/// <summary>Reason : « 3 connexions en commun », « Même classe », « Même niveau », « Club Robotique ».</summary>
public sealed record SuggestionDto(PersonCard Person, string Reason, int MutualCount);

/// <summary>Compteurs de l'onglet Réseau.</summary>
public sealed record NetworkSummary(int ReceivedRequests, int Connections);

// ======================= Publications =======================

/// <summary>
/// Texte en Markdown limité ; 10 images au plus (envoyées avant via /images) ; lien YouTube ou Facebook facultatif.
/// Visibility : Mes connexions ou Toute la FSM.
/// </summary>
public sealed record NetworkPostRequest(
    [property: MaxLength(NetworkLimits.PostBodyMax)] string? Body,
    NetworkVisibility Visibility,
    IReadOnlyList<Guid>? ImageIds,
    string? VideoUrl);

public sealed record UploadedImage(Guid Id, string Url, int Width, int Height);

public sealed record NetworkCommentsEnabledRequest(bool Enabled);

public sealed record LikeState(int LikeCount, bool LikedByMe);

public sealed record NetworkCommentDto(
    Guid Id, Guid? ParentId, NetworkAuthor Author, string Body, DateTimeOffset CreatedAt, NetworkCommentStatus Status,
    bool IsMine, bool CanDelete, bool CanReport, bool ReportedByMe);

public sealed record NetworkCommentRequest([property: Required, MaxLength(NetworkLimits.CommentMax)] string Body, Guid? ParentId);

public sealed record NetworkReportRequest(ReportReason Reason, [property: MaxLength(NetworkLimits.ReasonMax)] string? Comment);

/// <summary>Target : Profil, Photo ou Banniere.</summary>
public sealed record ProfileReportRequest(NetworkReportTarget Target, ReportReason Reason, [property: MaxLength(NetworkLimits.ReasonMax)] string? Comment);

// ======================= Modération =======================

/// <summary>
/// Contenu signalé (file de l'administration).<br/>
/// Preview : texte de la publication, du commentaire ou bio du profil ; ImageUrl : photo, bannière ou première image.<br/>
/// State : état actuel (Visible, Masquee…).
/// </summary>
public sealed record NetworkReportedItem(
    NetworkReportTarget TargetType,
    Guid TargetId,
    PersonCard Person,
    string? Preview,
    string? ImageUrl,
    string State,
    int ReportCount,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<string> Comments,
    DateTimeOffset LastReportAt,
    Guid? PostId);

public sealed record ModerationDecision([property: MaxLength(NetworkLimits.ReasonMax)] string? Reason);

public sealed record NetworkModerationLogDto(
    Guid Id, string ActorName, NetworkAction Action, NetworkReportTarget? TargetType, Guid? TargetId, PersonCard Person, string? Note, DateTimeOffset CreatedAt);

/// <summary>Until : fin de la suspension (dans le futur) ; Reason : motif (obligatoire, montré au compte).</summary>
public sealed record PostingSuspensionRequest(DateTimeOffset Until, [property: Required, MaxLength(NetworkLimits.ReasonMax)] string Reason);

public sealed record PostingSuspensionDto(Guid UserId, string Name, DateTimeOffset Until, string? Reason);
