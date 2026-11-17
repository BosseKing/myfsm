using System.Globalization;
using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.Modules.Timetable.Application;

/// <summary>Construit l'occupation des salles à partir des tables EduPage classrooms, periods, days, weeks, cards et lessons.</summary>
public static class RoomOccupancyBuilder
{
    public static RoomOccupancySnapshot Build(EduPageTimetableData data, DateTimeOffset fetchedAt)
    {
        var rooms = data.GetRows<EduPageClassroom>(EduPageTables.Classrooms)
            .Where(r => !string.IsNullOrWhiteSpace(r.Id))
            .Select(r => new RoomInfo(r.Id, string.IsNullOrWhiteSpace(r.Name) ? r.Short.Trim() : r.Name.Trim()))
            .ToList();

        var periods = data.GetRows<EduPagePeriod>(EduPageTables.Periods)
            .Where(p => int.TryParse(p.Period, out _))
            .Select(p => new PeriodInfo(int.Parse(p.Period, CultureInfo.InvariantCulture), ParseTime(p.StartTime), ParseTime(p.EndTime)))
            .OrderBy(p => p.Number)
            .ToList();

        var days = data.GetRows<EduPageDay>(EduPageTables.Days)
            .Where(d => int.TryParse(d.Id, out _))
            .Select(d => new DayInfo(int.Parse(d.Id, CultureInfo.InvariantCulture), d.Name.Trim()))
            .OrderBy(d => d.Index)
            .ToList();

        var weeks = data.GetRows<EduPageWeek>(EduPageTables.Weeks)
            .Where(w => int.TryParse(w.Id, out _))
            .Select(w => new WeekInfo(int.Parse(w.Id, CultureInfo.InvariantCulture), w.Name.Trim()))
            .OrderBy(w => w.Index)
            .ToList();

        var durations = data.GetRows<EduPageLesson>(EduPageTables.Lessons)
            .ToDictionary(l => l.Id, l => Math.Max(1, l.DurationPeriods), StringComparer.Ordinal);

        var slots = new List<RoomSlot>();
        foreach (var card in data.GetRows<EduPageCard>(EduPageTables.Cards))
        {
            if (card.ClassroomIds.Count == 0 || !int.TryParse(card.Period, out var firstPeriod))
            {
                continue; // créneau sans salle (stage, cours en ligne…)
            }

            var duration = durations.GetValueOrDefault(card.LessonId, 1);
            var weeksMask = string.IsNullOrEmpty(card.Weeks) ? "11" : card.Weeks;

            for (var day = 0; day < card.Days.Length; day++)
            {
                if (card.Days[day] != '1')
                {
                    continue;
                }

                for (var offset = 0; offset < duration; offset++)
                {
                    foreach (var room in card.ClassroomIds)
                    {
                        slots.Add(new RoomSlot(room, day, firstPeriod + offset, weeksMask));
                    }
                }
            }
        }

        return new RoomOccupancySnapshot(data.Year, data.TimetableNumber, fetchedAt, rooms, periods, days, weeks, slots);
    }

    private static TimeOnly ParseTime(string value) =>
        TimeOnly.TryParseExact(value, "H:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : default;
}
