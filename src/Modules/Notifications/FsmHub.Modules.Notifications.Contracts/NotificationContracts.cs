namespace FsmHub.Modules.Notifications.Contracts;

/// <summary>Catégories réglables (dans l'appli / push / désactivé). Compte et Modération ne se désactivent pas.</summary>
public enum NotificationCategory
{
    DemandesConnexion,
    ActiviteReseau,
    Commentaires,
    Invitations,
    ClubsGroupes,
    Annonces,
    AnnoncesImportantes,
    Rappels,
    Moderation,
    Compte,

    /// <summary>Cours : nouveau devoir, note publiée, commentaire de l'enseignant, prolongation (push par défaut).</summary>
    CoursDevoirs,

    /// <summary>Cours : nouveaux supports et annonces du flux (dans l'appli par défaut).</summary>
    CoursContenu,
}

public enum NotificationKind
{
    // Réseau
    ConnectionRequest,
    ConnectionAccepted,
    PostLiked,
    PostCommented,
    CommentReplied,

    // Clubs et groupes
    MembershipConfirmed,
    MembershipRefused,
    CommunityRoleChanged,
    ClubRequestApproved,
    ClubRequestRefused,
    ClubPost,
    ClubEvent,
    EventReminder,
    GroupInvitation,
    GroupRequestAccepted,
    GroupJoinRequest,
    GroupPost,
    CommunityPostCommented,
    CommunityCommentReplied,

    // Annonces
    Announcement,
    AnnouncementCommented,
    AnnouncementCommentReplied,

    // Modération
    ContentHidden,
    ContentRemoved,
    PostingSuspended,
    ModerationQueue,
    StorageAlert,

    // Compte
    AccountVerified,
    RoleChanged,
    MustReselectGroup,

    // Cours (Classroom)
    AssignmentNew,
    AssignmentReminder,
    GradePublished,
    SubmissionComment,
    SubmissionReopened,
    ExtensionGranted,
    CourseMaterial,
    CoursePost,
    CoursePostCommented,
    CourseJoinRequest,
    CourseGroupsLocked,
    CourseAdded,
}

/// <summary>Qui reçoit : résolu en arrière-plan, par lots (jamais dans la requête d'origine).</summary>
public enum AudienceKind
{
    /// <summary>Comptes listés dans Ids.</summary>
    Users,

    /// <summary>Étudiants vérifiés et actifs des classes Ids.</summary>
    Classes,

    /// <summary>Tous les comptes vérifiés et actifs (étudiants et enseignants) : annonce à toute la fac.</summary>
    AllMembers,

    /// <summary>Club Ids[0] : abonnés, membres confirmés et équipe.</summary>
    ClubAudience,

    /// <summary>Groupe Ids[0] : membres confirmés.</summary>
    GroupMembers,

    /// <summary>Communauté Ids[0] : administrateurs (équipe d'un club, admins d'un groupe).</summary>
    CommunityManagers,

    /// <summary>Événement (publication) Ids[0] : comptes qui ont cliqué « Ça m'intéresse » et y ont encore accès.</summary>
    EventInterested,

    /// <summary>Modérateurs : administration, plus les délégués vérifiés de Program / Level si renseignés.</summary>
    Moderators,

    /// <summary>Cours Ids[0] : étudiants inscrits (calculé au moment de l'envoi).</summary>
    CourseStudents,

    /// <summary>Devoir Ids[0] : étudiants inscrits qui n'ont encore rien rendu (rappel 24 h avant la date limite).</summary>
    AssignmentPending,
}

public sealed record Audience(AudienceKind Kind, IReadOnlyList<Guid> Ids, string? Program = null, int? Level = null)
{
    public static Audience User(Guid id) => new(AudienceKind.Users, [id]);

    public static Audience Users(IEnumerable<Guid> ids) => new(AudienceKind.Users, ids.Distinct().ToList());

    public static Audience Of(AudienceKind kind, Guid id) => new(kind, [id]);
}

/// <summary>Contenu à l'origine : vérifié à l'affichage (« Contenu indisponible » s'il n'est plus accessible).</summary>
public sealed record NotificationSource(string Module, string Type, string Id);

/// <summary>
/// Événement à notifier.<br/>
/// GroupKey : une seule notification vivante par destinataire et par clé (« like:{publication} » regroupe les J'aime).<br/>
/// Params : courts textes pour composer le message (nom du club, motif…), jamais de contenu de groupe secret.<br/>
/// Secret : groupe secret, push au texte neutre. Important : annonce « Importante » (push, reporté après les heures calmes).<br/>
/// MuteKeys : sourdines qui écartent un destinataire (« club:{id} », « group:{id} », « post:{id} », « cpost:{id} »).
/// </summary>
public sealed record NotificationEvent(
    NotificationKind Kind,
    Audience Audience,
    Guid? ActorId,
    NotificationSource? Source,
    string Url,
    string GroupKey,
    IReadOnlyDictionary<string, string>? Params = null,
    bool Secret = false,
    bool Important = false,
    IReadOnlyList<string>? MuteKeys = null,
    // Nombre réel d'auteurs lu à la source (ex. J'aime) : remplace le compteur du regroupement au lieu de l'incrémenter.
    int? ActorTotal = null);

/// <summary>
/// Publication des notifications. Ne lève jamais d'exception : une notification ne fait jamais échouer l'action
/// d'origine (base, Redis ou service push indisponibles : erreur journalisée).
/// </summary>
public interface INotifier
{
    /// <summary>Met l'événement en file ; les destinataires sont résolus en arrière-plan, par lots.</summary>
    Task PublishAsync(NotificationEvent notification, CancellationToken cancellationToken = default);

    /// <summary>Programme (ou reprogramme) un événement à une date ; la clé identifie le rappel (« reminder:{événement} »).</summary>
    Task ScheduleAsync(string key, DateTimeOffset at, NotificationEvent notification, CancellationToken cancellationToken = default);

    /// <summary>Annule un événement programmé (événement supprimé, retiré, devenu inaccessible).</summary>
    Task CancelAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Blocage : supprime les notifications échangées entre les deux comptes (dans les deux sens).</summary>
    Task ForgetBetweenAsync(Guid userA, Guid userB, CancellationToken cancellationToken = default);
}

/// <summary>Vérification d'accès d'un module : contenus encore visibles par ce compte (identifiants renvoyés).</summary>
public interface INotificationSourceProvider
{
    string Module { get; }

    Task<IReadOnlySet<string>> AccessibleAsync(Guid viewerId, IReadOnlyCollection<NotificationSource> sources, CancellationToken cancellationToken = default);
}

/// <summary>Audiences des cours (module Classroom), parcourues par identifiant de compte croissant.</summary>
public interface ICourseAudience
{
    Task<IReadOnlyList<Guid>> PageAsync(AudienceKind kind, Guid id, Guid? after, int take, CancellationToken cancellationToken = default);
}

/// <summary>Audiences des clubs et groupes (module Communities), parcourues par identifiant de compte croissant.</summary>
public interface ICommunityAudience
{
    Task<IReadOnlyList<Guid>> PageAsync(AudienceKind kind, Guid id, Guid? after, int take, CancellationToken cancellationToken = default);
}
