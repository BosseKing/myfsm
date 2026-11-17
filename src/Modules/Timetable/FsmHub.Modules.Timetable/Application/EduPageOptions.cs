using System.ComponentModel.DataAnnotations;

namespace FsmHub.Modules.Timetable.Application;

public sealed class EduPageOptions
{
    public const string Section = "EduPage";

    [Required, Url] public string BaseUrl { get; set; } = "https://fsm.edupage.org/";

    /// <summary>User-Agent identifiable envoyé à EduPage.</summary>
    [Required] public string UserAgent { get; set; } = "FsmHub-Sync/1.0 (+https://fsmhub.tn)";

    /// <summary>Délai maximal d'une requête HTTP (la réponse complète fait environ 2 Mo).</summary>
    [Range(5, 600)] public int TimeoutSeconds { get; set; } = 60;

    public EduPageSyncOptions Sync { get; set; } = new();
}

public sealed class EduPageSyncOptions
{
    /// <summary>Active la synchronisation nocturne automatique.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Récupère tout de suite l'emploi du temps quand la base n'en contient aucun (démarrage, base neuve),
    /// puis réessaie jusqu'à réussir. Indépendant de la synchro nocturne. Désactivé dans les tests.
    /// </summary>
    public bool FetchWhenMissing { get; set; } = true;

    /// <summary>Heure locale de la synchronisation quotidienne (HH:mm).</summary>
    [Required, RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")] public string DailyAt { get; set; } = "03:30";

    /// <summary>Fuseau horaire IANA de <see cref="DailyAt"/>.</summary>
    [Required] public string TimeZone { get; set; } = "Africa/Tunis";

    /// <summary>Nombre d'essais de récupération par synchronisation planifiée.</summary>
    [Range(1, 10)] public int Attempts { get; set; } = 3;

    /// <summary>Délai entre deux essais.</summary>
    [Range(0, 3600)] public int RetryDelaySeconds { get; set; } = 600;

    public TimeOnly DailyAtTime => TimeOnly.ParseExact(DailyAt, "HH:mm");

    public TimeZoneInfo ResolveTimeZone() =>
        TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out var zone) ? zone : TimeZoneInfo.Utc;
}
