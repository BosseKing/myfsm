using System.Text.Json;
using System.Text.Json.Serialization;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>
/// Tables de la base EduPage renvoyées par regularttGetData (r.dbiAccessorRes.tables).
/// Seules les classes sont exploitées aujourd'hui ; les salles, cours et créneaux serviront
/// à l'étape « emplois du temps / salles libres ».
/// </summary>
public static class EduPageTables
{
    public const string Globals = "globals";
    public const string Classes = "classes";
    public const string Classrooms = "classrooms";
    public const string Subjects = "subjects";
    public const string Teachers = "teachers";
    public const string Groups = "groups";
    public const string Periods = "periods";
    public const string Days = "days";
    public const string Weeks = "weeks";
    public const string DaysDefs = "daysdefs";
    public const string WeeksDefs = "weeksdefs";
    public const string TermsDefs = "termsdefs";

    /// <summary>Cours : matière, enseignants, classes/groupes, nombre de séances.</summary>
    public const string Lessons = "lessons";

    /// <summary>Créneaux placés : cours, période, jours (masque « 000100 »), semaines, salles.</summary>
    public const string Cards = "cards";
}

public sealed class EduPageClass
{
    /// <summary>Identifiant dans l'emploi du temps (référencé par lessons.classids). Ex : "-950".</summary>
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;

    /// <summary>Nom long, ex : « 1ère Année Mastère Professionnel … ».</summary>
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;

    /// <summary>Nom court, ex : MPISI1-TD1-TP1.</summary>
    [JsonPropertyName("short")] public string Short { get; init; } = string.Empty;
}

/// <summary>Contenu d'un emploi du temps EduPage, table par table.</summary>
public sealed class EduPageTimetableData(string timetableNumber, int? year, IReadOnlyDictionary<string, JsonElement> tables)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public string TimetableNumber { get; } = timetableNumber;

    /// <summary>Année EduPage (globals.edupage_year), ex : 2026.</summary>
    public int? Year { get; } = year;

    public IEnumerable<string> TableIds => tables.Keys;

    public bool HasTable(string tableId) => tables.ContainsKey(tableId);

    /// <summary>
    /// Lignes d'une table désérialisées en <typeparamref name="T"/> (ex : salles, cours, créneaux
    /// à l'étape suivante). Table absente → liste vide.
    /// </summary>
    public IReadOnlyList<T> GetRows<T>(string tableId) =>
        tables.TryGetValue(tableId, out var rows)
            ? rows.Deserialize<List<T>>(JsonOptions) ?? []
            : [];

    public IReadOnlyList<EduPageClass> Classes => GetRows<EduPageClass>(EduPageTables.Classes);
}

/// <summary>Salle (table classrooms).</summary>
public sealed class EduPageClassroom
{
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
    [JsonPropertyName("short")] public string Short { get; init; } = string.Empty;
}

/// <summary>Période horaire (table periods), ex : n° 1 = 08:30-10:00.</summary>
public sealed class EduPagePeriod
{
    [JsonPropertyName("period")] public string Period { get; init; } = string.Empty;
    [JsonPropertyName("starttime")] public string StartTime { get; init; } = string.Empty;
    [JsonPropertyName("endtime")] public string EndTime { get; init; } = string.Empty;
}

/// <summary>Jour (table days) : id "0" = lundi.</summary>
public sealed class EduPageDay
{
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
}

/// <summary>Semaine (table weeks) : Semaine A, Semaine B.</summary>
public sealed class EduPageWeek
{
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; init; } = string.Empty;
}

/// <summary>Créneau placé (table cards) : masques jours « 000100 » et semaines « 10 ».</summary>
public sealed class EduPageCard
{
    [JsonPropertyName("lessonid")] public string LessonId { get; init; } = string.Empty;
    [JsonPropertyName("period")] public string Period { get; init; } = string.Empty;
    [JsonPropertyName("days")] public string Days { get; init; } = string.Empty;
    [JsonPropertyName("weeks")] public string Weeks { get; init; } = string.Empty;
    [JsonPropertyName("classroomids")] public List<string> ClassroomIds { get; init; } = [];
}

/// <summary>Cours (table lessons) : seule la durée en périodes est utilisée ici.</summary>
public sealed class EduPageLesson
{
    [JsonPropertyName("id")] public string Id { get; init; } = string.Empty;
    [JsonPropertyName("durationperiods")] public int DurationPeriods { get; init; } = 1;
}

public sealed class EduPageException(string message, Exception? inner = null) : Exception(message, inner);
