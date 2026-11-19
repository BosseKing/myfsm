using System.Text.Json;
using System.Text.Json.Nodes;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>
/// Remplace fsm.edupage.org : renvoie les réponses brutes de tests/fixtures (199 classes réelles),
/// éventuellement modifiées (liste tronquée, autre année, classes renommées…), ou une erreur.
/// </summary>
public sealed class FakeEduPageClient : IEduPageClient
{
    /// <summary>Null = toutes les classes de la fixture ; sinon nombre de classes conservées.</summary>
    public int? KeepOnlyFirstClasses { get; set; }

    /// <summary>Remplace globals.edupage_year (simule une nouvelle année EduPage).</summary>
    public int? EdupageYear { get; set; }

    /// <summary>Modification libre des lignes de la table « classes ».</summary>
    public Action<JsonArray>? MutateClasses { get; set; }

    /// <summary>Modification libre des lignes de la table « classrooms » (ex. : nouveaux identifiants d'une nouvelle année).</summary>
    public Action<JsonArray>? MutateClassrooms { get; set; }

    /// <summary>Null = toutes les séances ; sinon nombre de séances (table « cards ») conservées.</summary>
    public int? KeepOnlyFirstCards { get; set; }

    public bool Fail { get; set; }

    public void Reset()
    {
        KeepOnlyFirstClasses = null;
        EdupageYear = null;
        MutateClasses = null;
        MutateClassrooms = null;
        KeepOnlyFirstCards = null;
        Fail = false;
    }

    public Task<IReadOnlyList<EduPageTimetableInfo>> GetTimetablesAsync(int schoolYear, CancellationToken cancellationToken)
    {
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
        var root = JsonNode.Parse(json.RootElement.GetRawText())!;

        foreach (var table in root["r"]!["dbiAccessorRes"]!["tables"]!.AsArray())
        {
            var id = (string?)table!["id"];
            if (id == EduPageTables.Classes)
            {
                var rows = table["data_rows"]!.AsArray();
                MutateClasses?.Invoke(rows);
                while (KeepOnlyFirstClasses is { } keep && rows.Count > keep)
                {
                    rows.RemoveAt(rows.Count - 1);
                }
            }
            else if (id == EduPageTables.Classrooms && MutateClassrooms is not null)
            {
                MutateClassrooms(table["data_rows"]!.AsArray());
            }
            else if (id == EduPageTables.Cards && KeepOnlyFirstCards is { } keepCards)
            {
                var rows = table["data_rows"]!.AsArray();
                while (rows.Count > keepCards)
                {
                    rows.RemoveAt(rows.Count - 1);
                }
            }
            else if (id == EduPageTables.Globals && EdupageYear is { } year)
            {
                table["data_rows"]![0]!["edupage_year"] = year;
            }
        }

        using var modified = JsonDocument.Parse(root.ToJsonString());
        return Task.FromResult(EduPageClient.ParseTimetableData(timetableNumber, modified.RootElement));
    }

    private static JsonDocument Load(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "edupage", name)));
}
