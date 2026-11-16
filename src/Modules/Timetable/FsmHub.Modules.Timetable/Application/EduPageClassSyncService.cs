using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>
/// Récupère la liste des classes sur EduPage et la transmet au module Groups (appel direct, sans HTTP).
/// En cas d'échec de récupération, l'échec est tracé et AUCUNE classe n'est modifiée ; le garde-fou
/// du module Groups bloque en plus toute liste vide ou anormalement courte.
/// </summary>
internal sealed partial class EduPageClassSyncService(
    IEduPageClient client,
    IGroupImporter importer,
    IOptions<EduPageOptions> options,
    TimeProvider clock,
    ILogger<EduPageClassSyncService> logger)
{
    public async Task<GroupImportResult> SyncAsync(GroupSyncTrigger trigger, int maxAttempts, CancellationToken cancellationToken)
    {
        var startedAt = clock.GetUtcNow();
        var sync = options.Value.Sync;
        Exception? lastError = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                var (timetable, data) = await FetchAsync(cancellationToken);
                var items = data.Classes
                    .Where(c => !string.IsNullOrWhiteSpace(c.Id) && !string.IsNullOrWhiteSpace(c.Short))
                    .Select(c => new GroupImportItem(c.Id.Trim(), c.Short.Trim(), CollapseSpaces(c.Name)))
                    .ToList();

                LogFetched(items.Count, timetable.Number, timetable.Text);
                return await importer.ImportAsync(
                    new GroupImportCommand(items, GroupSyncSource.EduPage, trigger, data.Year ?? timetable.Year, timetable.Number),
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                lastError = ex;
                LogAttemptFailed(ex, attempt, maxAttempts);
                if (attempt < maxAttempts)
                {
                    await Task.Delay(TimeSpan.FromSeconds(sync.RetryDelaySeconds), clock, cancellationToken);
                }
            }
        }

        var message = $"Récupération EduPage impossible après {maxAttempts} essai(s) : {lastError?.Message}";
        return await importer.RecordFailureAsync(GroupSyncSource.EduPage, trigger, message, startedAt, cancellationToken);
    }

    private async Task<(EduPageTimetableInfo Timetable, EduPageTimetableData Data)> FetchAsync(CancellationToken cancellationToken)
    {
        var zone = options.Value.Sync.ResolveTimeZone();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);

        var timetables = await client.GetTimetablesAsync(SchoolYear.Of(today), cancellationToken);
        var current = TimetableSelector.SelectCurrent(timetables, today)
            ?? throw new EduPageException($"Aucun emploi du temps visible parmi les {timetables.Count} publiés.");

        var data = await client.GetTimetableDataAsync(current.Number, cancellationToken);
        if (!data.HasTable(EduPageTables.Classes))
        {
            throw new EduPageException($"L'emploi du temps {current.Number} ne contient pas de table « classes ».");
        }

        return (current, data);
    }

    private static string? CollapseSpaces(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [LoggerMessage(Level = LogLevel.Information, Message = "EduPage : {Count} classes récupérées (emploi du temps {Number} « {Text} »).")]
    private partial void LogFetched(int count, string number, string text);

    [LoggerMessage(Level = LogLevel.Warning, Message = "EduPage : essai {Attempt}/{MaxAttempts} en échec.")]
    private partial void LogAttemptFailed(Exception ex, int attempt, int maxAttempts);
}
