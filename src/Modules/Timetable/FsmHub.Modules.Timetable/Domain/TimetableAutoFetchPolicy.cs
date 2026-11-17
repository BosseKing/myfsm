namespace FsmHub.Modules.Timetable.Domain;

/// <summary>État de la récupération automatique de l'emploi du temps (quand la base n'en contient aucun).</summary>
public enum AutoFetchState
{
    /// <summary>Rien à faire : un emploi du temps est en base (ou aucun essai n'a encore échoué).</summary>
    Idle,

    /// <summary>Échecs en cours : nouveaux essais automatiques.</summary>
    Retrying,

    /// <summary>24 h d'échecs d'affilée : plus d'essai automatique, on attend la synchro nocturne ou l'admin.</summary>
    Stopped,
}

/// <summary>Photo de l'état, pour l'écran admin.</summary>
public sealed record AutoFetchSnapshot(
    AutoFetchState State,
    int ConsecutiveFailures,
    DateTimeOffset? FailingSince,
    DateTimeOffset? LastAttemptAt,
    DateTimeOffset? NextAttemptAt,
    DateTimeOffset? StoppedAt,
    string? LastError);

/// <summary>
/// Règles de la récupération automatique quand aucun emploi du temps n'existe :
/// <list type="bullet">
/// <item>essais automatiques espacés de 30 s, 1 min, 2 min… jusqu'à 15 min ;</item>
/// <item>une visite d'étudiant peut déclencher un essai, mais au plus un toutes les 5 minutes (tous essais confondus) ;</item>
/// <item>après 24 h d'échecs d'affilée : arrêt des essais automatiques ET des essais par visite, jusqu'à ce qu'un
/// emploi du temps soit importé (synchro nocturne ou admin).</item>
/// </list>
/// Non thread-safe : l'appelant synchronise les accès.
/// </summary>
public sealed class TimetableAutoFetchPolicy
{
    public static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan VisitSpacing = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(24);

    private TimeSpan _retryDelay = FirstRetryDelay;

    public AutoFetchState State { get; private set; } = AutoFetchState.Idle;
    public int ConsecutiveFailures { get; private set; }
    public DateTimeOffset? FailingSince { get; private set; }
    public DateTimeOffset? LastAttemptAt { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public DateTimeOffset? StoppedAt { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Une visite d'étudiant peut-elle déclencher un essai maintenant ?</summary>
    public bool CanAttemptOnVisit(DateTimeOffset now) =>
        State != AutoFetchState.Stopped && (LastAttemptAt is null || now - LastAttemptAt >= VisitSpacing);

    public void RecordAttempt(DateTimeOffset now)
    {
        LastAttemptAt = now;
        NextAttemptAt = null;
    }

    /// <returns>true si cet échec fait basculer dans l'arrêt (24 h d'échecs d'affilée).</returns>
    public bool RecordFailure(DateTimeOffset now, string? error)
    {
        FailingSince ??= LastAttemptAt ?? now;
        ConsecutiveFailures++;
        LastError = error;

        if (now - FailingSince >= GiveUpAfter)
        {
            State = AutoFetchState.Stopped;
            StoppedAt = now;
            NextAttemptAt = null;
            return true;
        }

        State = AutoFetchState.Retrying;
        NextAttemptAt = now + _retryDelay;
        _retryDelay = TimeSpan.FromTicks(Math.Min(_retryDelay.Ticks * 2, MaxRetryDelay.Ticks));
        return false;
    }

    /// <summary>Un emploi du temps est en base (récupéré ici, ou par la synchro nocturne / admin) : tout repart à zéro.</summary>
    public void Reset()
    {
        State = AutoFetchState.Idle;
        ConsecutiveFailures = 0;
        FailingSince = null;
        NextAttemptAt = null;
        StoppedAt = null;
        LastError = null;
        _retryDelay = FirstRetryDelay;
    }

    public AutoFetchSnapshot Snapshot() =>
        new(State, ConsecutiveFailures, FailingSince, LastAttemptAt, NextAttemptAt, StoppedAt, LastError);
}
