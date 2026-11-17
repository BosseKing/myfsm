using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// L'emploi du temps doit toujours être disponible : dès que la base n'en contient aucun (démarrage, base
/// neuve, remise à zéro), il est récupéré sur EduPage tout de suite, puis réessayé jusqu'à réussir
/// (30 s, 1 min, 2 min… jusqu'à 15 min entre deux essais). Un étudiant qui ouvre la page à ce moment-là
/// déclenche un essai immédiat (au plus un toutes les 20 s). Une fois récupéré, l'emploi du temps reste en
/// base : il reste affiché même si EduPage tombe ensuite. Même verrou que la synchro nocturne et admin.
/// </summary>
internal sealed partial class TimetableCatchUpService(
    IServiceScopeFactory scopes,
    IOptions<EduPageOptions> options,
    TimeProvider clock,
    ILogger<TimetableCatchUpService> logger) : BackgroundService, ITimetableCatchUp
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MinSpacing = TimeSpan.FromSeconds(20);

    private readonly SemaphoreSlim _wakeUp = new(0, 1);
    private volatile bool _active;
    private DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;

    public bool IsActive => _active;

    public void Request()
    {
        if (!options.Value.Sync.FetchWhenMissing)
        {
            return;
        }

        _active = true;
        if (_wakeUp.CurrentCount == 0)
        {
            try { _wakeUp.Release(); } catch (SemaphoreFullException) { /* déjà réveillé */ }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Sync.FetchWhenMissing)
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), clock, stoppingToken); // laisse l'API finir de démarrer
            while (!stoppingToken.IsCancellationRequested)
            {
                await FetchUntilAvailableAsync(stoppingToken);
                _active = false;
                await _wakeUp.WaitAsync(stoppingToken); // réveillé si les données disparaissent (remise à zéro)
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task FetchUntilAvailableAsync(CancellationToken stoppingToken)
    {
        var delay = FirstDelay;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await HasTimetableAsync(stoppingToken))
                {
                    return;
                }

                _active = true;
                var spacing = _lastAttempt + MinSpacing - clock.GetUtcNow();
                if (spacing > TimeSpan.Zero)
                {
                    await Task.Delay(spacing, clock, stoppingToken);
                }

                _lastAttempt = clock.GetUtcNow();
                LogFetching();
                if (await TrySyncAsync(stoppingToken) && await HasTimetableAsync(stoppingToken))
                {
                    LogAvailable();
                    return;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogUnexpected(ex);
            }

            LogRetry(delay);
            // Attente avant le prochain essai, écourtée si un étudiant ouvre la page entre-temps.
            await _wakeUp.WaitAsync(delay, stoppingToken);
            delay = TimeSpan.FromTicks(Math.Min(delay.Ticks * 2, MaxDelay.Ticks));
        }
    }

    private async Task<bool> HasTimetableAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IClassTimetableStore>().GetCurrentAsync(cancellationToken) is not null;
    }

    /// <returns>false si EduPage n'a pas répondu ; true si la synchro a tourné (ou tourne déjà ailleurs).</returns>
    private async Task<bool> TrySyncAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var syncLock = scope.ServiceProvider.GetRequiredService<ISyncLock>();
        await using var handle = await syncLock.TryAcquireAsync(NightlyEduPageSyncService.LockName, TimeSpan.FromMinutes(10));
        if (handle is null)
        {
            return false; // synchro admin ou nocturne en cours : on revérifie au prochain tour
        }

        var result = await scope.ServiceProvider.GetRequiredService<EduPageClassSyncService>()
            .SyncAsync(GroupSyncTrigger.Automatic, maxAttempts: 1, cancellationToken);
        return result.Succeeded || result.GuardTriggered;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Aucun emploi du temps en base : récupération immédiate sur EduPage.")]
    private partial void LogFetching();

    [LoggerMessage(Level = LogLevel.Information, Message = "Emploi du temps récupéré : disponible pour les étudiants.")]
    private partial void LogAvailable();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Emploi du temps toujours indisponible : nouvel essai dans {Delay}.")]
    private partial void LogRetry(TimeSpan delay);

    [LoggerMessage(Level = LogLevel.Error, Message = "Erreur pendant la récupération automatique de l'emploi du temps.")]
    private partial void LogUnexpected(Exception ex);
}
