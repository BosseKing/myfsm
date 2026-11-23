using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Notifications.Application;

internal interface INotificationsDb
{
    DbSet<Notification> Notifications { get; }
    DbSet<NotificationJob> Jobs { get; }
    DbSet<PushSubscription> Subscriptions { get; }
    DbSet<NotificationSettings> Settings { get; }
    DbSet<Mute> Mutes { get; }
    DbSet<DeferredPush> DeferredPushes { get; }
    Microsoft.EntityFrameworkCore.Infrastructure.DatabaseFacade Database { get; }
    Microsoft.EntityFrameworkCore.ChangeTracking.ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Options du module (taille des lots, période de l'interrogation de la file).</summary>
public sealed class NotificationOptions
{
    public const string Section = "Notifications";

    /// <summary>Destinataires traités par lot (une transaction par lot).</summary>
    public int BatchSize { get; set; } = 500;

    /// <summary>Traitement en arrière-plan activé (désactivable dans certains tests).</summary>
    public bool WorkerEnabled { get; set; } = true;
}

internal static class EventJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static string Serialize(NotificationEvent e) => JsonSerializer.Serialize(e, Options);

    public static NotificationEvent Deserialize(string json) => JsonSerializer.Deserialize<NotificationEvent>(json, Options)!;
}

// ======================= DTO =======================

/// <summary>Acteur affiché (photo, nom). Null : notification sans acteur (compte, modération) ou acteur masqué.</summary>
public sealed record NotificationActor(Guid UserId, string Name, string? AvatarUrl);

/// <summary>
/// Notification prête à afficher.<br/>
/// Unavailable : le contenu source est supprimé, masqué ou devenu inaccessible : « Contenu indisponible », sans texte ni lien.
/// </summary>
public sealed record NotificationDto(
    Guid Id, NotificationKind Kind, NotificationCategory Category, string Text, string? Url, bool Unavailable, bool Read,
    DateTimeOffset UpdatedAt, NotificationActor? Actor, int ActorCount);

public sealed record NotificationPage(IReadOnlyList<NotificationDto> Items, DateTimeOffset? NextCursor);

public sealed record UnreadCount(int Count);

public sealed record OpenResult(string? Url, bool Unavailable);

/// <summary>Mode d'une catégorie ; CanDisable : faux pour Compte et Modération.</summary>
public sealed record CategorySetting(NotificationCategory Category, DeliveryMode Mode, bool CanDisable);

/// <summary>Réglages : modes par catégorie et heures calmes (heure de Tunis, 22:00 → 07:00 par défaut).</summary>
public sealed record SettingsDto(IReadOnlyList<CategorySetting> Categories, bool QuietEnabled, string QuietStart, string QuietEnd, bool PushAvailable);

public sealed record SettingsRequest(
    IReadOnlyDictionary<NotificationCategory, DeliveryMode> Modes,
    bool QuietEnabled,
    [property: RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")] string QuietStart,
    [property: RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")] string QuietEnd);

public sealed record MuteDto(string Key, string Label, DateTimeOffset CreatedAt);

public sealed record MuteRequest([property: Required, MaxLength(120)] string Label);

/// <summary>Abonnement envoyé par le navigateur (PushSubscription.toJSON()).</summary>
public sealed record SubscriptionRequest(
    [property: Required, MaxLength(1000)] string Endpoint,
    [property: Required, MaxLength(200)] string P256dh,
    [property: Required, MaxLength(100)] string Auth,
    [property: MaxLength(120)] string? Label);

public sealed record DeviceDto(Guid Id, string? Label, DateTimeOffset CreatedAt, DateTimeOffset? LastSuccessAt, bool ThisDevice);

public sealed record PushKey(string? PublicKey);

public sealed record UnsubscribeRequest([property: Required, MaxLength(1000)] string Endpoint);

// ======================= Textes =======================

/// <summary>Textes des notifications (composés à l'affichage : le regroupement reste à jour) et du push.</summary>
internal static class NotificationTexts
{
    public static string Compose(NotificationKind kind, IReadOnlyList<string> actors, int actorCount, int eventCount, IReadOnlyDictionary<string, string> p)
    {
        var a = Actors(actors, actorCount);
        string P(string key) => p.TryGetValue(key, out var v) ? v : string.Empty;
        var plural = actorCount > 1;
        return kind switch
        {
            NotificationKind.ConnectionRequest => $"{a} veut se connecter avec toi",
            NotificationKind.ConnectionAccepted => $"{a} a accepté ta demande de connexion",
            NotificationKind.PostLiked => $"{a} {(plural ? "ont" : "a")} aimé ta publication",
            NotificationKind.PostCommented => $"{a} {(plural ? "ont" : "a")} commenté ta publication",
            NotificationKind.CommentReplied => $"{a} {(plural ? "ont" : "a")} répondu à ton commentaire",
            NotificationKind.MembershipConfirmed => $"Ton adhésion au club {P("community")} est confirmée",
            NotificationKind.MembershipRefused => $"Ton adhésion au club {P("community")} n'a pas été confirmée",
            NotificationKind.CommunityRoleChanged => P("role").Length == 0
                ? $"Tu ne fais plus partie de l'équipe de {P("community")}"
                : $"Tu es maintenant {P("role")} de {P("community")}",
            NotificationKind.ClubRequestApproved => $"Ta demande de création du club {P("community")} est validée",
            NotificationKind.ClubRequestRefused => $"Ta demande de création du club {P("community")} est refusée" + Reason(P("reason")),
            NotificationKind.ClubPost => $"{P("community")} a publié" + Quote(P("excerpt")),
            NotificationKind.ClubEvent => $"{P("community")} organise un événement" + Quote(P("excerpt")),
            NotificationKind.EventReminder => $"Rappel : l'événement de {P("community")} commence dans 1 heure" + Quote(P("excerpt")),
            NotificationKind.GroupInvitation => $"{a} t'invite à rejoindre le groupe {P("community")}",
            NotificationKind.GroupRequestAccepted => $"Ta demande pour rejoindre {P("community")} est acceptée",
            NotificationKind.GroupJoinRequest => $"{a} {(plural ? "demandent" : "demande")} à rejoindre {P("community")}",
            NotificationKind.GroupPost => $"{a} {(plural ? "ont" : "a")} publié dans {P("community")}",
            NotificationKind.CommunityPostCommented => $"{a} {(plural ? "ont" : "a")} commenté ta publication dans {P("community")}",
            NotificationKind.CommunityCommentReplied => $"{a} {(plural ? "ont" : "a")} répondu à ton commentaire dans {P("community")}",
            NotificationKind.Announcement => (p.ContainsKey("important") ? "Annonce importante : " : "Nouvelle annonce : ") + P("title"),
            NotificationKind.AnnouncementCommented => $"{a} {(plural ? "ont" : "a")} commenté ton annonce « {P("title")} »",
            NotificationKind.AnnouncementCommentReplied => $"{a} {(plural ? "ont" : "a")} répondu à ton commentaire sous « {P("title")} »",
            NotificationKind.ContentHidden => $"Ton {P("what")} a été masqué après plusieurs signalements, en attente de modération",
            NotificationKind.ContentRemoved => $"Ton {P("what")} a été retiré par la modération" + Reason(P("reason")),
            NotificationKind.PostingSuspended => $"Tu ne peux plus publier ni commenter jusqu'au {P("until")}" + Reason(P("reason")),
            NotificationKind.ModerationQueue => eventCount > 1
                ? $"{eventCount} nouveaux éléments à modérer ({P("where")})"
                : $"Un nouvel élément à modérer ({P("where")})",
            NotificationKind.StorageAlert => $"Stockage : {P("used")} utilisés sur {P("quota")} ({P("percent")} %)" + (P("courses").Length > 0 ? $". Cours presque pleins : {P("courses")}" : string.Empty),
            NotificationKind.AccountVerified => actors.Count > 0 ? $"Ton compte a été vérifié par {actors[0]}" : "Ton compte est vérifié",
            NotificationKind.RoleChanged => $"Tu es maintenant {P("role")}",
            NotificationKind.MustReselectGroup => "Choisis ta classe pour continuer à utiliser myFsm",
            NotificationKind.AssignmentNew => $"Nouveau devoir dans {P("course")} : {P("title")}, à rendre le {P("due")}",
            NotificationKind.AssignmentReminder => $"Rappel : « {P("title")} » ({P("course")}) est à rendre avant le {P("due")}",
            NotificationKind.GradePublished => $"Ta note pour « {P("title")} » ({P("course")}) est disponible",
            NotificationKind.SubmissionComment => $"{a} a commenté ton rendu « {P("title")} » ({P("course")})",
            NotificationKind.SubmissionReopened => $"{a} a rouvert ton rendu « {P("title")} » ({P("course")}) : tu peux déposer une nouvelle version",
            NotificationKind.ExtensionGranted => $"Prolongation pour « {P("title")} » ({P("course")}) : à rendre le {P("due")}",
            NotificationKind.CourseMaterial => $"Nouveau support dans {P("course")} : {P("title")}",
            NotificationKind.CoursePost => $"{a} a publié dans {P("course")}" + Quote(P("excerpt")),
            NotificationKind.CoursePostCommented => $"{a} {(plural ? "ont" : "a")} commenté ta publication dans {P("course")}",
            NotificationKind.CourseJoinRequest => $"{a} {(plural ? "demandent" : "demande")} à rejoindre {P("course")} avec le code d'accès",
            NotificationKind.CourseGroupsLocked => P("count") == "0"
                ? $"Groupes de « {P("title")} » ({P("course")}) verrouillés : tous les étudiants ont un groupe"
                : $"Groupes de « {P("title")} » ({P("course")}) verrouillés : {P("count")} sans groupe ({P("names")})",
            NotificationKind.CourseAdded => $"{a} t'a ajouté au cours {P("course")}",
            _ => "Nouvelle notification",
        };
    }

    /// <summary>Texte du push : neutre pour un groupe secret (rien sur l'écran verrouillé).</summary>
    public static (string Title, string Body) Push(NotificationKind kind, string text, bool secret) =>
        secret
            ? ("myFsm", kind switch
            {
                NotificationKind.GroupInvitation => "Tu as reçu une invitation dans un groupe",
                NotificationKind.CommunityPostCommented or NotificationKind.CommunityCommentReplied => "Nouvelle réponse dans un de tes groupes",
                NotificationKind.EventReminder => "Rappel d'un événement d'un de tes groupes",
                _ => "Nouvelle publication dans un de tes groupes",
            })
            : ("myFsm", text);

    private static string Actors(IReadOnlyList<string> names, int count) => names.Count switch
    {
        0 => count > 1 ? $"{count} personnes" : "Quelqu'un",
        _ when count <= 1 => names[0],
        _ when count == 2 && names.Count >= 2 => $"{names[0]} et {names[1]}",
        _ => $"{names[0]} et {count - 1} autre{(count - 1 > 1 ? "s" : "")}",
    };

    private static string Reason(string reason) => string.IsNullOrWhiteSpace(reason) ? string.Empty : $" : {reason}";

    private static string Quote(string text) => string.IsNullOrWhiteSpace(text) ? string.Empty : $" : « {text} »";
}
