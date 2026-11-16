using System.Text.Json;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>
/// Remplace fsm.edupage.org : renvoie les réponses brutes de tests/fixtures (199 classes réelles),
/// une liste tronquée, ou une erreur.
/// </summary>
public sealed class FakeEduPageClient : IEduPageClient
{
    /// <summary>Null = toutes les classes de la fixture ; sinon nombre de classes conservées.</summary>
    public int? KeepOnlyFirstClasses { get; set; }

    public bool Fail { get; set; }

    public int Calls { get; private set; }

    public void Reset()
    {
        KeepOnlyFirstClasses = null;
        Fail = false;
    }

    public Task<IReadOnlyList<EduPageTimetableInfo>> GetTimetablesAsync(int schoolYear, CancellationToken cancellationToken)
    {
        Calls++;
        if (Fail)
        {
            throw new HttpRequestException("fsm.edupage.org injoignable (simulé)");
        }

        using var json = Load("ttviewer_getTTViewerData.json");
        return Task.FromResult(EduPageClient.ParseTimetables(json.RootElement));
    }

    public Task<EduPageTimetableData> GetTimetableDataAsync(string timetableNumber, CancellationToken cancellationToken)
    {
        using var json = Load("regulartt_20_reduced.json");
        if (KeepOnlyFirstClasses is not { } keep)
        {
            return Task.FromResult(EduPageClient.ParseTimetableData(timetableNumber, json.RootElement));
        }

        // Réécrit la fixture en ne gardant que les N premières classes.
        var node = System.Text.Json.Nodes.JsonNode.Parse(json.RootElement.GetRawText())!;
        foreach (var table in node["r"]!["dbiAccessorRes"]!["tables"]!.AsArray())
        {
            if ((string?)table!["id"] == EduPageTables.Classes)
            {
                var rows = table["data_rows"]!.AsArray();
                while (rows.Count > keep)
                {
                    rows.RemoveAt(rows.Count - 1);
                }
            }
        }

        using var truncated = JsonDocument.Parse(node.ToJsonString());
        return Task.FromResult(EduPageClient.ParseTimetableData(timetableNumber, truncated.RootElement));
    }

    private static JsonDocument Load(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "edupage", name)));
}
