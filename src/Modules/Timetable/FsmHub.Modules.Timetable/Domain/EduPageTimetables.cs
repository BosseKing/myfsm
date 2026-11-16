namespace FsmHub.Modules.Timetable.Domain;

/// <summary>
/// Emploi du temps publié sur EduPage (ex : n° « 20 », « Semestre I 2026-2027 »). EduPage en publie
/// un par semestre ; les anciens sont masqués (<see cref="Hidden"/>).
/// </summary>
public sealed record EduPageTimetableInfo(string Number, int Year, string Text, DateOnly DateFrom, bool Hidden);

public static class TimetableSelector
{
    /// <summary>
    /// Emploi du temps en vigueur : parmi les visibles, celui qui a commencé le plus récemment ;
    /// à défaut (rentrée pas encore commencée), le prochain à commencer. Null si aucun n'est visible.
    /// </summary>
    public static EduPageTimetableInfo? SelectCurrent(IEnumerable<EduPageTimetableInfo> timetables, DateOnly today)
    {
        var visible = timetables.Where(t => !t.Hidden).ToList();
        return visible.Where(t => t.DateFrom <= today).MaxBy(t => t.DateFrom)
            ?? visible.Where(t => t.DateFrom > today).MinBy(t => t.DateFrom);
    }
}

public static class SchoolYear
{
    /// <summary>Année EduPage d'une date : 2026 pour l'année universitaire 2026-2027 (bascule en août).</summary>
    public static int Of(DateOnly date) => date.Month >= 8 ? date.Year : date.Year - 1;
}

public static class DailySchedule
{
    /// <summary>Prochaine occurrence (en UTC) de l'heure locale <paramref name="at"/> dans le fuseau <paramref name="zone"/>.</summary>
    public static DateTimeOffset NextOccurrence(DateTimeOffset nowUtc, TimeOnly at, TimeZoneInfo zone)
    {
        var localNow = TimeZoneInfo.ConvertTime(nowUtc, zone);
        var candidateDate = DateOnly.FromDateTime(localNow.DateTime);

        for (var i = 0; i < 3; i++)
        {
            var local = candidateDate.AddDays(i).ToDateTime(at, DateTimeKind.Unspecified);
            if (zone.IsInvalidTime(local))
            {
                local = local.AddHours(1); // heure sautée au passage à l'heure d'été
            }

            var occurrence = new DateTimeOffset(local, zone.GetUtcOffset(local));
            if (occurrence > nowUtc)
            {
                return occurrence.ToUniversalTime();
            }
        }

        throw new InvalidOperationException("Impossible de calculer la prochaine exécution.");
    }
}
