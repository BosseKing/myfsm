using FsmHub.Modules.Notifications.Contracts;

namespace FsmHub.Modules.Notifications.Domain;

/// <summary>Où une catégorie de notifications arrive.</summary>
public enum DeliveryMode
{
    Desactive,
    Appli,
    Push,
}

public enum JobStatus
{
    EnAttente,
    EnCours,
    Termine,
    Echec,
}

/// <summary>
/// Notification d'un compte : une seule vivante par clé de regroupement (« Yasmine et 4 autres ont aimé… »).
/// LastJobId : dernier événement appliqué — un événement rejoué (redémarrage au milieu d'un lot) ne l'applique pas deux fois.
/// </summary>
public sealed class Notification
{
    public Guid Id { get; set; }
    public Guid RecipientId { get; set; }
    public NotificationCategory Category { get; set; }
    public NotificationKind Kind { get; set; }
    public string GroupKey { get; set; } = string.Empty;
    public string? SourceModule { get; set; }
    public string? SourceType { get; set; }
    public string? SourceId { get; set; }
    public string Url { get; set; } = string.Empty;

    /// <summary>Derniers acteurs (3 au plus, le plus récent d'abord) et nombre total d'acteurs distincts.</summary>
    public List<Guid> ActorIds { get; set; } = [];

    public int ActorCount { get; set; }

    /// <summary>Nombre d'événements regroupés depuis la dernière lecture (éléments à modérer).</summary>
    public int EventCount { get; set; }

    public Dictionary<string, string> Params { get; set; } = [];
    public bool Secret { get; set; }
    public bool Important { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Guid LastJobId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Événement à distribuer : destinataires résolus par lots, avancement enregistré à chaque lot.</summary>
public sealed class NotificationJob
{
    public Guid Id { get; set; }
    public string EventJson { get; set; } = string.Empty;

    /// <summary>Événement programmé (rappel) : unique, reprogrammé ou annulé par sa clé.</summary>
    public string? ScheduleKey { get; set; }

    public DateTimeOffset NotBefore { get; set; }
    public JobStatus Status { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }

    /// <summary>Dernier destinataire traité (destinataires parcourus par identifiant croissant).</summary>
    public Guid? Cursor { get; set; }

    public int Delivered { get; set; }
    public int Attempts { get; set; }
    public string? Error { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Abonnement Web Push d'un appareil (supprimé si le service push répond 404 ou 410).</summary>
public sealed class PushSubscription
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string P256dh { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public string? Label { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastSuccessAt { get; set; }
}

/// <summary>Réglages d'un compte (absent : valeurs par défaut).</summary>
public sealed class NotificationSettings
{
    public Guid UserId { get; set; }
    public Dictionary<string, string> Modes { get; set; } = [];
    public TimeOnly QuietStart { get; set; } = NotificationRules.DefaultQuietStart;
    public TimeOnly QuietEnd { get; set; } = NotificationRules.DefaultQuietEnd;
    public bool QuietEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Sourdine : un club, un groupe ou une publication (clé « club:{id} », « group:{id} », « post:{id} », « cpost:{id} »).</summary>
public sealed class Mute
{
    public Guid UserId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Push d'une annonce « Importante » arrivée pendant les heures calmes : envoyé à leur fin si elle est toujours visible.</summary>
public sealed class DeferredPush
{
    public Guid NotificationId { get; set; }
    public Guid RecipientId { get; set; }
    public DateTimeOffset DueAt { get; set; }
}

public static class NotificationRules
{
    public static readonly TimeOnly DefaultQuietStart = new(22, 0);
    public static readonly TimeOnly DefaultQuietEnd = new(7, 0);
    public static readonly TimeSpan Retention = TimeSpan.FromDays(90);
    public const int PushPerHour = 10;
    public const int MaxActors = 3;

    public static readonly TimeZoneInfo Tunis =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone) ? zone : TimeZoneInfo.CreateCustomTimeZone("Tunis", TimeSpan.FromHours(1), "Tunis", "Tunis");

    public static NotificationCategory CategoryOf(NotificationKind kind, bool important) => kind switch
    {
        NotificationKind.ConnectionRequest => NotificationCategory.DemandesConnexion,
        NotificationKind.ConnectionAccepted or NotificationKind.PostLiked => NotificationCategory.ActiviteReseau,
        NotificationKind.PostCommented or NotificationKind.CommentReplied or NotificationKind.CommunityPostCommented
            or NotificationKind.CommunityCommentReplied or NotificationKind.AnnouncementCommented
            or NotificationKind.AnnouncementCommentReplied => NotificationCategory.Commentaires,
        NotificationKind.GroupInvitation => NotificationCategory.Invitations,
        NotificationKind.EventReminder or NotificationKind.AssignmentReminder => NotificationCategory.Rappels,
        NotificationKind.AssignmentNew or NotificationKind.GradePublished or NotificationKind.SubmissionComment
            or NotificationKind.SubmissionReopened or NotificationKind.ExtensionGranted => NotificationCategory.CoursDevoirs,
        NotificationKind.CourseMaterial or NotificationKind.CoursePost or NotificationKind.CourseJoinRequest
            or NotificationKind.CourseGroupsLocked or NotificationKind.CourseAdded => NotificationCategory.CoursContenu,
        NotificationKind.CoursePostCommented => NotificationCategory.Commentaires,
        NotificationKind.Announcement => important ? NotificationCategory.AnnoncesImportantes : NotificationCategory.Annonces,
        NotificationKind.ContentHidden or NotificationKind.ContentRemoved or NotificationKind.PostingSuspended
            or NotificationKind.ModerationQueue or NotificationKind.StorageAlert => NotificationCategory.Moderation,
        NotificationKind.AccountVerified or NotificationKind.RoleChanged or NotificationKind.MustReselectGroup => NotificationCategory.Compte,
        _ => NotificationCategory.ClubsGroupes,
    };

    /// <summary>Par défaut en push : demandes de connexion, invitations, commentaires et réponses, annonces importantes, rappels.</summary>
    public static DeliveryMode DefaultMode(NotificationCategory category) => category switch
    {
        NotificationCategory.DemandesConnexion or NotificationCategory.Invitations or NotificationCategory.Commentaires
            or NotificationCategory.AnnoncesImportantes or NotificationCategory.Rappels or NotificationCategory.CoursDevoirs => DeliveryMode.Push,
        _ => DeliveryMode.Appli,
    };

    /// <summary>Compte et Modération : jamais désactivables (au moins dans l'appli).</summary>
    public static bool CanDisable(NotificationCategory category) =>
        category is not (NotificationCategory.Compte or NotificationCategory.Moderation);

    public static DeliveryMode ModeOf(NotificationSettings? settings, NotificationCategory category)
    {
        if (settings is not null && settings.Modes.TryGetValue(category.ToString(), out var raw) && Enum.TryParse<DeliveryMode>(raw, out var mode))
        {
            return mode == DeliveryMode.Desactive && !CanDisable(category) ? DeliveryMode.Appli : mode;
        }

        return DefaultMode(category);
    }

    /// <summary>
    /// Push reporté à la fin des heures calmes (au lieu d'être abandonné) : annonce « Importante », et rappel
    /// 24 h avant la date limite d'un devoir.
    /// </summary>
    public static bool DeferredAfterQuietHours(NotificationKind kind, bool important) =>
        (kind == NotificationKind.Announcement && important) || kind == NotificationKind.AssignmentReminder;

    /// <summary>Regroupement : les J'aime et commentaires s'accumulent ; la file de modération repart de zéro après lecture.</summary>
    public static bool ResetOnRead(NotificationKind kind) => kind == NotificationKind.ModerationQueue;

    /// <summary>Heure de Tunis dans la plage calme (plage qui peut passer minuit : 22:00 → 07:00).</summary>
    public static bool IsQuiet(NotificationSettings? settings, DateTimeOffset now)
    {
        if (settings is { QuietEnabled: false })
        {
            return false;
        }

        var (start, end) = (settings?.QuietStart ?? DefaultQuietStart, settings?.QuietEnd ?? DefaultQuietEnd);
        var local = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Tunis).DateTime);
        return start == end ? false : start < end ? local >= start && local < end : local >= start || local < end;
    }

    /// <summary>Prochaine fin des heures calmes (heure de Tunis), en UTC.</summary>
    public static DateTimeOffset QuietEndAfter(NotificationSettings? settings, DateTimeOffset now)
    {
        var end = settings?.QuietEnd ?? DefaultQuietEnd;
        var local = TimeZoneInfo.ConvertTime(now, Tunis);
        var candidate = local.Date + end.ToTimeSpan();
        if (candidate <= local.DateTime)
        {
            candidate = candidate.AddDays(1);
        }

        return new DateTimeOffset(candidate, Tunis.GetUtcOffset(candidate)).ToUniversalTime();
    }
}
