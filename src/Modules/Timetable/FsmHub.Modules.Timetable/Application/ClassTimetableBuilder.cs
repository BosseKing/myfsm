using System.Globalization;
using System.Text.Json;
using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>
/// Construit l'emploi du temps de toutes les classes à partir des tables EduPage déjà téléchargées
/// (cards = séances placées, lessons = cours, subjects, teachers, classrooms, groups, periods).
/// Les enseignants ne sont conservés que sous forme de nom affiché : aucune fiche n'est créée.
/// </summary>
internal static class ClassTimetableBuilder
{
    public static BuiltTimetable Build(EduPageTimetableData data, DateOnly? fallbackValidFrom = null)
    {
        var periods = data.GetRows<EduPagePeriod>(EduPageTables.Periods)
            .Select(p => TryPeriod(p))
            .OfType<TimetablePeriod>()
            .OrderBy(p => p.Number)
            .ToList();
        var periodByNumber = periods.ToDictionary(p => p.Number);

        var lessons = data.GetRows<EduPageLesson>(EduPageTables.Lessons).ToDictionary(l => l.Id);
        var subjects = data.GetRows<EduPageSubject>(EduPageTables.Subjects).ToDictionary(s => s.Id, s => s.Name);
        var teachers = data.GetRows<EduPageTeacher>(EduPageTables.Teachers).ToDictionary(t => t.Id, t => SessionNaming.Collapse(t.Short));
        var rooms = data.GetRows<EduPageClassroom>(EduPageTables.Classrooms)
            .ToDictionary(r => r.Id, r => SessionNaming.Collapse(string.IsNullOrWhiteSpace(r.Short) ? r.Name : r.Short));
        var groups = data.GetRows<EduPageGroup>(EduPageTables.Groups).ToDictionary(g => g.Id);

        var sessions = new List<TimetableSession>();
        foreach (var card in data.GetRows<EduPageCard>(EduPageTables.Cards))
        {
            if (!lessons.TryGetValue(card.LessonId, out var lesson)
                || !int.TryParse(card.Period, NumberStyles.Integer, CultureInfo.InvariantCulture, out var startPeriod)
                || !periodByNumber.TryGetValue(startPeriod, out var first))
            {
                continue; // séance non placée ou incohérente
            }

            var endPeriod = startPeriod + Math.Max(1, lesson.DurationPeriods) - 1;
            var last = periodByNumber.GetValueOrDefault(endPeriod) ?? periods.Where(p => p.Number <= endPeriod).Last();
            var (subject, kind) = SessionNaming.Split(
                lesson.SubjectId is not null && subjects.TryGetValue(lesson.SubjectId, out var name) ? name : "Cours");

            var classes = lesson.ClassIds.Distinct().Select(classId => new SessionClass(classId, SubgroupOf(lesson, classId, groups))).ToList();
            var teacherNames = lesson.TeacherIds.Select(id => teachers.GetValueOrDefault(id)).OfType<string>().Where(n => n.Length > 0).ToList();
            var roomNames = card.ClassroomIds.Select(id => rooms.GetValueOrDefault(id)).OfType<string>().Where(n => n.Length > 0).ToList();

            // Masque jours « 000100 » : un caractère par jour, lundi en premier (rarement plusieurs jours).
            for (var i = 0; i < card.Days.Length; i++)
            {
                if (card.Days[i] != '1')
                {
                    continue;
                }

                sessions.Add(new TimetableSession(
                    card.Id, lesson.Id, i + 1, startPeriod, last.Number, first.Start, last.End,
                    WeekPatterns.Parse(card.Weeks), subject, kind, teacherNames, roomNames, classes));
            }
        }

        var validity = TimetableValidity.Parse(ReadValidityText(data));
        return new BuiltTimetable(
            periods,
            sessions.OrderBy(s => s.Day).ThenBy(s => s.StartPeriod).ThenBy(s => s.Subject, StringComparer.Ordinal).ToList(),
            validity?.From ?? fallbackValidFrom,
            validity?.To);
    }

    /// <summary>Sous-groupe de la classe pour ce cours : null si toute la classe est concernée.</summary>
    private static string? SubgroupOf(EduPageLesson lesson, string classId, IReadOnlyDictionary<string, EduPageGroup> groups)
    {
        var ofClass = lesson.GroupIds.Select(id => groups.GetValueOrDefault(id)).OfType<EduPageGroup>()
            .Where(g => g.ClassId == classId).ToList();
        if (ofClass.Count == 0 || ofClass.Any(g => g.EntireClass))
        {
            return null;
        }

        return string.Join(" / ", ofClass.Select(g => SessionNaming.Collapse(g.Name)).Distinct().Order(StringComparer.Ordinal));
    }

    private static TimetablePeriod? TryPeriod(EduPagePeriod p) =>
        int.TryParse(p.Period, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
        && TimeOnly.TryParseExact(p.StartTime, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start)
        && TimeOnly.TryParseExact(p.EndTime, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end)
            ? new TimetablePeriod(n, start, end)
            : null;

    private static string? ReadValidityText(EduPageTimetableData data)
    {
        var globals = data.GetRows<JsonElement>(EduPageTables.Globals);
        return globals.Count > 0
            && globals[0].TryGetProperty("settings", out var settings)
            && settings.ValueKind == JsonValueKind.Object
            && settings.TryGetProperty("m_strDateBellowTimeTable", out var text)
            && text.ValueKind == JsonValueKind.String
                ? text.GetString()
                : null;
    }
}
