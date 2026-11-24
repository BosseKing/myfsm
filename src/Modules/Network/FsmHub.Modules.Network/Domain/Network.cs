using FsmHub.Modules.Network.Contracts;

namespace FsmHub.Modules.Network.Domain;

/// <summary>Qui peut m'envoyer une demande de connexion.</summary>
public enum RequestPolicy
{
    TousLesComptes,
    ConnexionsDeMesConnexions,
}

/// <summary>Qui voit la liste de mes connexions.</summary>
public enum ConnectionsVisibility
{
    TousLesComptes,
    MesConnexions,
    MoiSeul,
}

public enum RequestStatus
{
    EnAttente,

    /// <summary>Ignorée par le destinataire : disparaît de ses invitations, reste « en attente » pour l'expéditeur (90 jours).</summary>
    Ignoree,

    Acceptee,

    /// <summary>Refusée : nouvelle demande possible après 30 jours.</summary>
    Refusee,

    /// <summary>Retirée par l'expéditeur, ou annulée par un blocage.</summary>
    Retiree,

    /// <summary>Sans réponse depuis 90 jours.</summary>
    Expiree,
}

/// <summary>Contenus signalables du réseau (type du contenu pour le moteur d'interactions ; l'identifiant d'un profil, d'une photo ou d'une bannière est celui du compte).</summary>
public enum NetworkReportTarget
{
    Profil,
    Photo,
    Banniere,
    Publication,
}

/// <summary>Profil public : créé automatiquement (adresse générée et fixe) au premier besoin.</summary>
public sealed class Profile
{
    public Guid UserId { get; set; }
    public string Handle { get; set; } = string.Empty;
    public string? Bio { get; set; }
    public List<string> Tags { get; set; } = [];
    public string? LinkedIn { get; set; }
    public string? GitHub { get; set; }
    public string? Website { get; set; }

    /// <summary>Version de la photo (horodatage) : dans l'adresse, donc une nouvelle photo change d'adresse (cache navigateur).</summary>
    public long? AvatarVersion { get; set; }

    /// <summary>Octets stockés pour la photo (toutes tailles) ; null : à relire dans le stockage (rattrapage).</summary>
    public long? AvatarBytes { get; set; }

    public long? BannerVersion { get; set; }

    /// <summary>Octets stockés pour la bannière (toutes tailles) ; null : à relire dans le stockage (rattrapage).</summary>
    public long? BannerBytes { get; set; }
    public RequestPolicy RequestPolicy { get; set; }
    public ConnectionsVisibility ConnectionsVisibility { get; set; }
    public DateTimeOffset? PostingSuspendedUntil { get; set; }
    public string? PostingSuspensionReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Connexion mutuelle : une ligne par paire, le plus petit identifiant d'abord (une seule connexion possible).</summary>
public sealed class Connection
{
    public Guid UserA { get; set; }
    public Guid UserB { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ConnectionRequest
{
    public Guid Id { get; set; }
    public Guid SenderId { get; set; }
    public Guid RecipientId { get; set; }

    /// <summary>Paire ordonnée : une seule demande ouverte (en attente ou ignorée) par paire, quel que soit le sens.</summary>
    public Guid PairLow { get; set; }

    public Guid PairHigh { get; set; }
    public string? Message { get; set; }
    public RequestStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? AnsweredAt { get; set; }
}

public sealed class Block
{
    public Guid BlockerId { get; set; }
    public Guid BlockedId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class Post
{
    public Guid Id { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = string.Empty;
    public NetworkVisibility Visibility { get; set; }
    public string? VideoSource { get; set; }
    public string? VideoRef { get; set; }
    public NetworkPostStatus Status { get; set; }
    public bool CommentsEnabled { get; set; } = true;

    /// <summary>Ressources jointes (liens vers des ressources en ligne, 3 au plus) : jamais de copie du fichier.</summary>
    public List<Guid> ResourceIds { get; set; } = [];

    public int LikeCount { get; set; }

    /// <summary>Commentaires visibles (recopié du moteur d'interactions à chaque changement, pour les listes).</summary>
    public int CommentCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? EditedAt { get; set; }
    public List<PostImage> Images { get; set; } = [];
}

/// <summary>Image envoyée (WebP 640 et 1 280 px, sans EXIF) : rattachée à une publication à sa création.</summary>
public sealed class PostImage
{
    public Guid Id { get; set; }
    public Guid? PostId { get; set; }
    public Guid UploadedBy { get; set; }
    public int Position { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    /// <summary>Octets stockés (deux tailles WebP) ; null : à relire dans le stockage (rattrapage).</summary>
    public long? SizeBytes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class PostLike
{
    public Guid PostId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
