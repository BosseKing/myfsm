using System.Text.Json;

namespace FsmHub.UnitTests;

/// <summary>Réponses EduPage brutes enregistrées dans tests/fixtures/edupage.</summary>
internal static class Fixtures
{
    public static JsonDocument Load(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "edupage", name)));

    public const string Viewer = "ttviewer_getTTViewerData.json";
    public const string Timetable20 = "regulartt_20_reduced.json";
}
