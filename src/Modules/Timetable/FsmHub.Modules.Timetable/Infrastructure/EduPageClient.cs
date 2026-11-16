using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Client des endpoints JSON publics qu'utilise la page https://fsm.edupage.org/timetable/
/// (aucun parsing HTML, aucun navigateur) :
/// <list type="bullet">
/// <item><c>POST /timetable/server/ttviewer.js?__func=getTTViewerData</c> — liste des emplois du temps</item>
/// <item><c>POST /timetable/server/regulartt.js?__func=regularttGetData</c> — contenu d'un emploi du temps</item>
/// </list>
/// Corps : <c>{"__args":[null, X], "__gsh":"00000000"}</c> (accès public, sans session).
/// Erreurs EduPage : <c>{"e": "..."}</c> ou <c>{"r": {"error": "..."}}</c> avec un statut HTTP 200.
/// </summary>
internal sealed class EduPageClient(HttpClient http) : IEduPageClient
{
    public const string ViewerPath = "timetable/server/ttviewer.js?__func=getTTViewerData";
    public const string TimetablePath = "timetable/server/regulartt.js?__func=regularttGetData";

    public async Task<IReadOnlyList<EduPageTimetableInfo>> GetTimetablesAsync(int schoolYear, CancellationToken cancellationToken)
    {
        using var document = await PostAsync(ViewerPath, schoolYear, cancellationToken);
        return ParseTimetables(document.RootElement);
    }

    public async Task<EduPageTimetableData> GetTimetableDataAsync(string timetableNumber, CancellationToken cancellationToken)
    {
        using var document = await PostAsync(TimetablePath, timetableNumber, cancellationToken);
        return ParseTimetableData(timetableNumber, document.RootElement);
    }

    private async Task<JsonDocument> PostAsync(string path, object argument, CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object?> { ["__args"] = new object?[] { null, argument }, ["__gsh"] = "00000000" };
        using var response = await http.PostAsJsonAsync(path, body, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    internal static IReadOnlyList<EduPageTimetableInfo> ParseTimetables(JsonElement root)
    {
        var r = GetResult(root);
        if (!r.TryGetProperty("regular", out var regular) || !regular.TryGetProperty("timetables", out var list))
        {
            throw new EduPageException("Réponse getTTViewerData inattendue : r.regular.timetables absent.");
        }

        return list.EnumerateArray()
            .Select(t => new EduPageTimetableInfo(
                t.GetProperty("tt_num").GetString() ?? string.Empty,
                t.TryGetProperty("year", out var y) && y.TryGetInt32(out var year) ? year : 0,
                t.TryGetProperty("text", out var text) ? text.GetString()?.Trim() ?? string.Empty : string.Empty,
                DateOnly.ParseExact(t.GetProperty("datefrom").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                t.TryGetProperty("hidden", out var hidden) && hidden.ValueKind == JsonValueKind.True))
            .ToList();
    }

    internal static EduPageTimetableData ParseTimetableData(string timetableNumber, JsonElement root)
    {
        var r = GetResult(root);
        if (r.TryGetProperty("error", out var error))
        {
            throw new EduPageException($"EduPage : {error}");
        }

        if (!r.TryGetProperty("dbiAccessorRes", out var dbi) || !dbi.TryGetProperty("tables", out var tables))
        {
            throw new EduPageException("Réponse regularttGetData inattendue : r.dbiAccessorRes.tables absent.");
        }

        var rows = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var table in tables.EnumerateArray())
        {
            if (table.TryGetProperty("id", out var id) && table.TryGetProperty("data_rows", out var data))
            {
                rows[id.GetString()!] = data.Clone(); // Clone : survit à la libération du JsonDocument
            }
        }

        int? year = null;
        if (rows.TryGetValue(EduPageTables.Globals, out var globals)
            && globals.GetArrayLength() > 0
            && globals[0].TryGetProperty("edupage_year", out var y))
        {
            year = y.ValueKind switch
            {
                JsonValueKind.Number when y.TryGetInt32(out var n) => n,
                JsonValueKind.String when int.TryParse(y.GetString(), out var s) => s,
                _ => null,
            };
        }

        return new EduPageTimetableData(timetableNumber, year, rows);
    }

    private static JsonElement GetResult(JsonElement root)
    {
        if (root.TryGetProperty("e", out var e))
        {
            throw new EduPageException($"EduPage a renvoyé une erreur : {e}");
        }

        return root.TryGetProperty("r", out var r)
            ? r
            : throw new EduPageException("Réponse EduPage inattendue : propriété « r » absente.");
    }
}
