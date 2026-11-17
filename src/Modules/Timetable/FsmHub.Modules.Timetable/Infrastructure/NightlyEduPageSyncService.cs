using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Synchronise les classes une fois par nuit (EduPage:Sync:DailyAt, fuseau EduPage:Sync:TimeZone).
/// Verrou Redis partagé avec la synchro admin et la récupération automatique (TimetableCatchUpService).
/// </summary>
internal sealed partial class NightlyEduPageSyncService(
    IServiceScopeFactory scopes,
    IOptionsMonitor<EduPageOptions> options,
    TimeProvider clock,
    ILogger<NightlyEduPageSyncService> logger) : BackgroundService
{
    public const string LockName = "edupage-class-sync";
    private static readonly TimeSpan LockLease = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.CurrentValue.Sync.Enabled)
        {
            LogDisabled();
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var sync = options.CurrentValue.Sync;
            var next = DailySchedule.NextOccurrence(clock.GetUtcNow(), sync.DailyAtTime, sync.ResolveTimeZone());
            LogNextRun(next);

            try
            {
                await Task.Delay(next - clock.GetUtcNow(), clock, stoppingToken);
                await RunOnceAsync(sync.Attempts, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogUnexpected(ex); // on reprogramme pour la nuit suivante
            }
        }
    }

    private async Task RunOnceAsync(int attempts, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var syncLock = scope.ServiceProvider.GetRequiredService<ISyncLock>();
        await using var handle = await syncLock.TryAcquireAsync(LockName, LockLease);
        if (handle is null)
        {
            LogLocked();
            return;
        }

        var service = scope.ServiceProvider.GetRequiredService<EduPageClassSyncService>();
        var result = await service.SyncAsync(GroupSyncTrigger.Scheduled, attempts, cancellationToken);
        LogCompleted(result.Succeeded, result.Created, result.Deactivated);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Synchronisation EduPage nocturne désactivée (EduPage:Sync:Enabled=false).")]
    private partial void LogDisabled();

    [LoggerMessage(Level = LogLevel.Information, Message = "Prochaine synchronisation EduPage : {Next:u}.")]
    private partial void LogNextRun(DateTimeOffset next);

    [LoggerMessage(Level = LogLevel.Information, Message = "Synchronisation EduPage déjà en cours sur une autre instance : ignorée.")]
    private partial void LogLocked();

    [LoggerMessage(Level = LogLevel.Information, Message = "Synchronisation EduPage nocturne terminée : succès={Succeeded}, {Created} créées, {Deactivated} désactivées.")]
    private partial void LogCompleted(bool succeeded, int created, int deactivated);

    [LoggerMessage(Level = LogLevel.Error, Message = "Erreur inattendue pendant la synchronisation EduPage nocturne.")]
    private partial void LogUnexpected(Exception ex);
}
