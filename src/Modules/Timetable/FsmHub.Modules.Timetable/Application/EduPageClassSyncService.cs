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
    IOptionsMonitor<RoomOccupancyOptions> roomOptions,
    IRoomCatalog roomCatalog,
    IClassTimetableImporter timetableImporter,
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
                var result = await importer.ImportAsync(
                    new GroupImportCommand(items, GroupSyncSource.EduPage, trigger, data.Year ?? timetable.Year, timetable.Number),
                    cancellationToken);

                await ImportClassTimetablesAsync(timetable, data, cancellationToken);
                await SyncRoomCatalogAsync(data, cancellationToken);
                return result;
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

    /// <summary>
    /// Catalogue des salles (flag Timetable:RoomOccupancy:Enabled) : même réponse EduPage, aucune requête en plus.
    /// Salles de la table « classrooms » et salles citées par les séances. Un échec ici n'affecte rien d'autre.
    /// </summary>
    private async Task SyncRoomCatalogAsync(EduPageTimetableData data, CancellationToken cancellationToken)
    {
        if (!roomOptions.CurrentValue.Enabled)
        {
            return;
        }

        try
        {
            var rooms = data.GetRows<EduPageClassroom>(EduPageTables.Classrooms)
                // Clé : le nom court, comme dans les séances (ClassTimetableBuilder) ; affichage : le nom long, plus lisible.
                .Select(r => ((string?)r.Id, string.IsNullOrWhiteSpace(r.Short) ? r.Name : r.Short, string.IsNullOrWhiteSpace(r.Name) ? r.Short : r.Name))
                .ToList();
            var count = await roomCatalog.SyncCatalogAsync(rooms, complete: true, cancellationToken);
            LogRoomCatalogSaved(count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogRoomCatalogFailed(ex);
        }
    }

    /// <summary>Emplois du temps par classe : un échec ici n'affecte pas la synchronisation des classes.</summary>
    private async Task ImportClassTimetablesAsync(EduPageTimetableInfo timetable, EduPageTimetableData data, CancellationToken cancellationToken)
    {
        try
        {
            await timetableImporter.ImportAsync(timetable, data, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogTimetableImportFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Import de l'emploi du temps par classe en échec (classes non affectées, version précédente conservée).")]
    private partial void LogTimetableImportFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Catalogue des salles mis à jour : {Rooms} salles.")]
    private partial void LogRoomCatalogSaved(int rooms);

    [LoggerMessage(Level = LogLevel.Error, Message = "Mise à jour du catalogue des salles en échec (classes et emploi du temps non affectés).")]
    private partial void LogRoomCatalogFailed(Exception ex);

    private static string? CollapseSpaces(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [LoggerMessage(Level = LogLevel.Information, Message = "EduPage : {Count} classes récupérées (emploi du temps {Number} « {Text} »).")]
    private partial void LogFetched(int count, string number, string text);

    [LoggerMessage(Level = LogLevel.Warning, Message = "EduPage : essai {Attempt}/{MaxAttempts} en échec.")]
    private partial void LogAttemptFailed(Exception ex, int attempt, int maxAttempts);
}
