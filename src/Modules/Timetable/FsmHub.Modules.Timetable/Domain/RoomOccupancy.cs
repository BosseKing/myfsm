namespace FsmHub.Modules.Timetable.Domain;

public sealed record RoomInfo(string Id, string Name);

public sealed record PeriodInfo(int Number, TimeOnly Start, TimeOnly End);

/// <summary>Jour de la semaine EduPage : 0 = lundi … 5 = samedi.</summary>
public sealed record DayInfo(int Index, string Name);

/// <summary>Semaine d'alternance : 0 = A, 1 = B.</summary>
public sealed record WeekInfo(int Index, string Name);

/// <param name="RoomId">Salle occupée.</param>
/// <param name="Day">Jour (0 = lundi).</param>
/// <param name="Period">Période horaire (1 = première).</param>
/// <param name="Weeks">Masque des semaines occupées : « 11 » = A et B, « 10 » = A, « 01 » = B.</param>
public sealed record RoomSlot(string RoomId, int Day, int Period, string Weeks);

/// <summary>Occupation des salles d'un emploi du temps EduPage, capturée lors de la synchronisation nocturne.</summary>
public sealed record RoomOccupancySnapshot(
    int? EdupageYear,
    string TimetableNumber,
    DateTimeOffset FetchedAt,
    IReadOnlyList<RoomInfo> Rooms,
    IReadOnlyList<PeriodInfo> Periods,
    IReadOnlyList<DayInfo> Days,
    IReadOnlyList<WeekInfo> Weeks,
    IReadOnlyList<RoomSlot> Slots);

public static class RoomAvailability
{
    /// <summary>Vrai si le créneau occupe la semaine <paramref name="week"/> (null = n'importe laquelle).</summary>
    public static bool OccupiesWeek(RoomSlot slot, int? week) =>
        week is { } w ? w < slot.Weeks.Length && slot.Weeks[w] == '1' : slot.Weeks.Contains('1');

    /// <summary>
    /// Salles libres un jour et une période donnés. Sans semaine précisée, une salle n'est libre
    /// que si elle l'est en semaine A ET en semaine B.
    /// </summary>
    public static IReadOnlyList<RoomInfo> FreeRooms(RoomOccupancySnapshot snapshot, int day, int period, int? week = null)
    {
        var occupied = snapshot.Slots
            .Where(s => s.Day == day && s.Period == period && OccupiesWeek(s, week))
            .Select(s => s.RoomId)
            .ToHashSet(StringComparer.Ordinal);

        return snapshot.Rooms.Where(r => !occupied.Contains(r.Id)).OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
    }
}
