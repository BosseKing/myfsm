using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// L'emploi du temps doit toujours être disponible : dès que la base n'en contient aucun (démarrage, base
/// neuve, remise à zéro), il est récupéré sur EduPage tout de suite, puis réessayé selon
/// <see cref="TimetableAutoFetchPolicy"/> (visites : au plus un essai / 5 min ; arrêt après 24 h d'échecs, en
/// attendant la synchro nocturne ou l'admin). Une fois récupéré, il reste en base même si EduPage tombe.
/// Même verrou que la synchro nocturne et admin. L'état est en mémoire : un redémarrage relance les essais.
/// </summary>
internal sealed partial class TimetableCatchUpService(
    IServiceScopeFactory scopes,
    IOptions<EduPageOptions> options,
    TimeProvider clock,
    ILogger<TimetableCatchUpService> logger) : BackgroundService, ITimetableCatchUp
{
    /// <summary>Arrêté : on revérifie la base (sans appeler EduPage) pour repartir dès qu'une synchro a réussi.</summary>
    private static readonly TimeSpan StoppedCheckInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LockedRetryDelay = TimeSpan.FromSeconds(30);

    private readonly TimetableAutoFetchPolicy _policy = new();
    private readonly Lock _gate = new();
    private readonly SemaphoreSlim _wakeUp = new(0, 1);
    private volatile bool _syncing;

    public bool Enabled => options.Value.Sync.FetchWhenMissing;

    public bool IsSyncing => _syncing;

    public AutoFetchSnapshot Snapshot()
    {
        lock (_gate)
        {
            return _policy.Snapshot();
        }
    }

    public void Request()
    {
        if (!Enabled)
        {
            return;
        }

        lock (_gate)
        {
            if (_syncing || !_policy.CanAttemptOnVisit(clock.GetUtcNow()))
            {
                return; // essai en cours, essai il y a moins de 5 min, ou arrêt après 24 h d'échecs
            }
        }

        if (_wakeUp.CurrentCount == 0)
        {
            try { _wakeUp.Release(); } catch (SemaphoreFullException) { /* déjà réveillé */ }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), clock, stoppingToken); // laisse l'API finir de démarrer
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunOnceAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            if (await HasTimetableAsync(stoppingToken))
            {
                lock (_gate)
                {
                    _policy.Reset();
                }

                await _wakeUp.WaitAsync(stoppingToken); // réveillé par une visite si les données disparaissent
                return;
            }

            AutoFetchState state;
            lock (_gate)
            {
                state = _policy.State;
            }

            if (state == AutoFetchState.Stopped)
            {
                await _wakeUp.WaitAsync(StoppedCheckInterval, stoppingToken);
                return;
            }

            lock (_gate)
            {
                _policy.RecordAttempt(clock.GetUtcNow());
                _syncing = true;
            }

            LogFetching();
            var (outcome, error) = await TrySyncAsync(stoppingToken);
            _syncing = false;

            if (outcome == SyncOutcome.Locked)
            {
                await _wakeUp.WaitAsync(LockedRetryDelay, stoppingToken); // synchro admin / nocturne en cours
                return;
            }

            if (outcome == SyncOutcome.Ran && await HasTimetableAsync(stoppingToken))
            {
                lock (_gate)
                {
                    _policy.Reset();
                }

                LogAvailable();
                return;
            }

            await AfterFailureAsync(error ?? "Aucun emploi du temps importé.", stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _syncing = false;
            LogUnexpected(ex);
            await AfterFailureAsync(ex.Message, stoppingToken);
        }
    }

    private async Task AfterFailureAsync(string error, CancellationToken stoppingToken)
    {
        bool stopped;
        AutoFetchSnapshot snapshot;
        lock (_gate)
        {
            stopped = _policy.RecordFailure(clock.GetUtcNow(), error);
            snapshot = _policy.Snapshot();
        }

        if (stopped)
        {
            LogGaveUp(snapshot.ConsecutiveFailures, snapshot.FailingSince, error);
            return;
        }

        var wait = (snapshot.NextAttemptAt ?? clock.GetUtcNow()) - clock.GetUtcNow();
        LogRetry(snapshot.ConsecutiveFailures, wait, error);
        // Attente avant le prochain essai, écourtée par une visite (au plus une toutes les 5 min).
        await _wakeUp.WaitAsync(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, stoppingToken);
    }

    private async Task<bool> HasTimetableAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IClassTimetableStore>().GetCurrentAsync(cancellationToken) is not null;
    }

    private enum SyncOutcome
    {
        Ran,
        Failed,
        Locked,
    }

    private async Task<(SyncOutcome Outcome, string? Error)> TrySyncAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var syncLock = scope.ServiceProvider.GetRequiredService<ISyncLock>();
        await using var handle = await syncLock.TryAcquireAsync(NightlyEduPageSyncService.LockName, TimeSpan.FromMinutes(10));
        if (handle is null)
        {
            return (SyncOutcome.Locked, null);
        }

        var result = await scope.ServiceProvider.GetRequiredService<EduPageClassSyncService>()
            .SyncAsync(GroupSyncTrigger.Automatic, maxAttempts: 1, cancellationToken);
        return result.Succeeded || result.GuardTriggered ? (SyncOutcome.Ran, result.Error) : (SyncOutcome.Failed, result.Error);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Aucun emploi du temps en base : récupération immédiate sur EduPage.")]
    private partial void LogFetching();

    [LoggerMessage(Level = LogLevel.Information, Message = "Emploi du temps récupéré : disponible pour les étudiants.")]
    private partial void LogAvailable();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Emploi du temps toujours indisponible ({Failures} échec(s) d'affilée) : nouvel essai dans {Delay}. Erreur : {Error}")]
    private partial void LogRetry(int failures, TimeSpan delay, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Récupération automatique de l'emploi du temps ARRÊTÉE après 24 h d'échecs ({Failures} échecs depuis {Since:u}). "
        + "En attente de la synchro nocturne ou d'une synchro admin. Dernière erreur : {Error}")]
    private partial void LogGaveUp(int failures, DateTimeOffset? since, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Erreur pendant la récupération automatique de l'emploi du temps.")]
    private partial void LogUnexpected(Exception ex);
}
