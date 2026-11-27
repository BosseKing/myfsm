namespace FsmHub.Modules.Traffic.Domain;

/// <summary>Qui fait la requête, d'après son User-Agent (et la vérification DNS pour les moteurs de recherche).</summary>
public enum ClientKind
{
    /// <summary>Navigateur (site, PWA).</summary>
    Navigateur,

    /// <summary>Application mobile myFsm.</summary>
    Application,

    /// <summary>Robot de moteur de recherche (Google…), vérifié ou non.</summary>
    MoteurRecherche,

    /// <summary>Robot d'intelligence artificielle (GPTBot, ClaudeBot, CCBot, PerplexityBot…).</summary>
    RobotIa,

    /// <summary>Outil d'aspiration ou navigateur automatisé (curl, python-requests, Scrapy, HeadlessChrome…).</summary>
    Aspirateur,

    /// <summary>Autre robot déclaré (bot, crawler, spider…) ou client non identifié.</summary>
    Robot,

    /// <summary>Aucun User-Agent.</summary>
    Vide,
}

/// <summary>Décision prise pour une requête (enregistrée dans le journal).</summary>
public enum TrafficDecision
{
    Autorisee,
    RobotBloque,
    IaBloquee,

    /// <summary>Se présente comme Google (ou un autre moteur) sans en avoir l'adresse : usurpation.</summary>
    UsurpationBloquee,
    LimiteDepassee,
    IpBannie,
}

/// <summary>Une requête reçue (journal des visites, conservé 90 jours par défaut).</summary>
public sealed class TrafficRequest
{
    public Guid Id { get; init; }
    public DateTimeOffset At { get; init; }
    public string Ip { get; init; } = string.Empty;

    /// <summary>Code pays ISO 3166 (« TN », « FR »), « LOCAL » pour un réseau privé, null si inconnu.</summary>
    public string? Country { get; init; }

    public string Method { get; init; } = string.Empty;

    /// <summary>Chemin sans la chaîne de requête (jamais de jeton ni de recherche dans le journal).</summary>
    public string Path { get; init; } = string.Empty;

    public int Status { get; init; }
    public int DurationMs { get; init; }
    public string? UserAgent { get; init; }
    public ClientKind ClientKind { get; init; }
    public string? BotName { get; init; }
    public TrafficDecision Decision { get; init; }
    public Guid? UserId { get; init; }
}

/// <summary>Adresse bannie à la main par l'administration (les bannissements automatiques sont dans Redis).</summary>
public sealed class IpBan
{
    public string Ip { get; init; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>Null : jusqu'à levée manuelle.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    public Guid? CreatedBy { get; init; }
}
