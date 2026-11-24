namespace FsmHub.Modules.Interactions.Contracts;

/// <summary>Contenu d'un module (« Network », « Post », id) : publication, annonce, ressource, profil…</summary>
public sealed record ContentRef(string Module, string Type, Guid Id);

/// <summary>
/// Droits d'un compte sur un contenu, décidés par le module propriétaire (jamais par le moteur).
/// HideOnReports : le contenu est masqué automatiquement au 3e signalement (les annonces : non, l'administration décide).
/// OwnerId : auteur du contenu (on ne signale pas son propre contenu). Label : libellé dans les files de modération.
/// CanDeleteComments : supprimer les commentaires des autres sans être modérateur (réseau : l'auteur de la publication).
/// Scope : regroupement propre au module (club, groupe…) pour filtrer une file de modération.
/// ShortAuthorNames : étudiants affichés « Prénom N. » (clubs et groupes), enseignants et administration en entier.
/// </summary>
public sealed record ContentAccess(
    bool CanView, bool CanComment, bool CanModerate, Guid? OwnerId, bool HideOnReports = true, string? Label = null, bool CanDeleteComments = false,
    string? Scope = null, bool ShortAuthorNames = false);

/// <summary>Commentaire, tel que le moteur le décrit aux modules (notifications, compteurs).</summary>
public sealed record CommentEvent(Guid CommentId, ContentRef Content, Guid AuthorId, Guid? ParentId, Guid? ParentAuthorId, Guid? ActorId);

public enum CommentChange
{
    /// <summary>Masqué automatiquement au 3e signalement.</summary>
    Masque,

    /// <summary>Retiré par la modération (motif).</summary>
    Retire,

    /// <summary>Supprimé par son auteur ou un modérateur.</summary>
    Supprime,

    /// <summary>Remis en ligne par un modérateur.</summary>
    Retabli,

    /// <summary>Signalé (sans être masqué) : la file de modération change.</summary>
    Signale,
}

/// <summary>
/// Contrat de chaque module propriétaire de contenus commentables ou signalables, appelé PAR LOTS.
/// Un contenu absent de la réponse de <see cref="AccessAsync"/> est interdit (404).
/// </summary>
public interface IInteractionModule
{
    string Module { get; }

    Task<IReadOnlyDictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IReadOnlyCollection<ContentRef> contents, CancellationToken cancellationToken = default);

    /// <summary>
    /// Commentaires que ce compte modère EN PLUS des droits sur le contenu (annonces : le délégué modère les commentaires
    /// des étudiants de sa filière et de son niveau). Par défaut : aucun.
    /// </summary>
    Task<IReadOnlySet<Guid>> ExtraModeratedCommentsAsync(Guid viewerId, IReadOnlyCollection<CommentEvent> comments, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

    /// <summary>
    /// Commentaires à placer en tête de la file de ce compte (clubs et groupes : ceux transmis à l'administration).
    /// Par défaut : aucun.
    /// </summary>
    Task<IReadOnlySet<Guid>> PriorityCommentsAsync(Guid viewerId, IReadOnlyCollection<CommentEvent> comments, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());

    /// <summary>Nouveau commentaire ou réponse : notifications, compteur du contenu.</summary>
    Task OnCommentAddedAsync(CommentEvent comment, CancellationToken cancellationToken = default);

    /// <summary>Commentaire masqué, retiré, supprimé, rétabli ou signalé : compteur, notifications, file de modération.</summary>
    Task OnCommentChangedAsync(CommentEvent comment, CommentChange change, string? reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Contenu signalé. <paramref name="hide"/> : 3e signalement et masquage automatique demandé par le module
    /// (<see cref="ContentAccess.HideOnReports"/>) : le module masque son contenu et prévient.
    /// </summary>
    Task OnContentReportedAsync(ContentRef content, int activeReports, bool hide, CancellationToken cancellationToken = default);
}

/// <summary>
/// Signalements actifs d'un contenu ou d'un commentaire (files de modération des modules). Commentaire : Content a le
/// type « Comment » et Parent est le contenu commenté. FirstAt : plus ancien signalement actif.
/// </summary>
public sealed record ReportSummary(
    ContentRef Content, int Count, IReadOnlyDictionary<string, int> Reasons, IReadOnlyList<string> Comments, DateTimeOffset LastAt,
    DateTimeOffset FirstAt, ContentRef? Parent = null);

/// <summary>Trace de modération (qui, quand, quoi, pourquoi), commune à tous les modules.</summary>
public sealed record ModerationEntry(
    ContentRef Target, Guid? TargetUserId, Guid? ActorId, string ActorName, string Action, string? Reason, string? Note, DateTimeOffset At);

/// <summary>Services du moteur pour les modules : compteurs, signalements, trace.</summary>
public interface IInteractions
{
    /// <summary>Commentaires écrits depuis cette date dans ce module (statistiques ; supprimés exclus).</summary>
    Task<int> RecentCommentCountAsync(string module, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Commentaires visibles par contenu.</summary>
    Task<IReadOnlyDictionary<Guid, int>> CommentCountsAsync(string module, string type, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Contenus de ce module ayant des signalements actifs (commentaires compris si demandé), les plus signalés d'abord.</summary>
    Task<IReadOnlyList<ReportSummary>> OpenReportsAsync(string module, bool includeComments = false, CancellationToken cancellationToken = default);

    /// <summary>Un commentaire (même supprimé), ou null.</summary>
    Task<CommentEvent?> FindCommentAsync(Guid commentId, CancellationToken cancellationToken = default);

    /// <summary>Contenus de cette liste que ce compte a déjà signalés (signalement actif).</summary>
    Task<IReadOnlySet<Guid>> ReportedByAsync(Guid viewerId, string module, string type, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Après une décision sur le contenu : ses signalements actifs sont classés.</summary>
    Task ClearReportsAsync(ContentRef content, CancellationToken cancellationToken = default);

    Task LogAsync(ModerationEntry entry, CancellationToken cancellationToken = default);

    /// <summary>Trace d'un contenu, ou (target null) dernières actions du module ; la plus récente d'abord.</summary>
    Task<IReadOnlyList<ModerationEntry>> HistoryAsync(string module, ContentRef? target, int take = 100, CancellationToken cancellationToken = default);

    /// <summary>Commentaires masqués ou signalés de ce module que ce compte peut modérer (badge de la file).</summary>
    Task<int> CommentQueueCountAsync(Guid viewerId, string module, CancellationToken cancellationToken = default);
}
