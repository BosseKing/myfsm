using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FsmHub.Modules.Timetable.Domain;

/// <summary>Type de salle (déduit du nom EduPage, corrigeable par l'admin).</summary>
public enum RoomType
{
    Salle,
    Amphi,
    Labo,
}

/// <summary>Bâtiment, type et étage déduits du nom EduPage (null : inconnu).</summary>
public sealed record RoomGuess(string? Building, RoomType Type, int? Floor);

public static partial class RoomNames
{
    /// <summary>Nom affiché : espaces superflus retirés.</summary>
    public static string Display(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Clé stable d'une salle, basée sur le nom normalisé (jamais sur l'identifiant EduPage, qui change chaque
    /// année) : minuscules sans accents, séparateurs remplacés par « - ». « INF.301 », « INF 301 » → « inf-301 ».
    /// </summary>
    public static string Key(string name)
    {
        var decomposed = Display(name).Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            builder.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
        }

        var key = Dashes().Replace(builder.ToString(), "-").Trim('-');
        return key.Length > 80 ? key[..80] : key;
    }

    [GeneratedRegex("-{2,}")]
    private static partial Regex Dashes();
}

/// <summary>
/// Règles de déduction depuis le nom EduPage. Ce ne sont que des valeurs par défaut : l'admin les corrige,
/// et ses corrections ne sont jamais écrasées par la synchronisation.
/// </summary>
public static partial class RoomRules
{
    [GeneratedRegex(@"^A-(\d+|[A-Z])$")] private static partial Regex Amphi();
    [GeneratedRegex(@"(?:^|[^0-9])([1-4])\d\d(?![0-9])")] private static partial Regex ThreeDigits();
    [GeneratedRegex(@"CH ?II\b|CHII\b")] private static partial Regex ChimieII();
    [GeneratedRegex(@"CH ?I\b|CHI\b")] private static partial Regex ChimieI();
    [GeneratedRegex(@"CH\b|-CH|\dCH")] private static partial Regex Chimie();
    [GeneratedRegex(@"^\d{3}$")] private static partial Regex Plain();

    public static RoomGuess Guess(string name)
    {
        var u = RoomNames.Display(name).ToUpperInvariant();
        var type = RoomType.Salle;
        string? building = null;

        if (Amphi().IsMatch(u)) { type = RoomType.Amphi; building = "Amphis"; }
        else if (u.StartsWith("LABO", StringComparison.Ordinal)) { type = RoomType.Labo; building = ChimieII().IsMatch(u) ? "Chimie II" : ChimieI().IsMatch(u) ? "Chimie I" : null; }
        else if (u.StartsWith("INF", StringComparison.Ordinal)) { type = RoomType.Labo; building = "Informatique"; }
        else if (u.StartsWith("BIB", StringComparison.Ordinal)) { building = "Bibliothèque"; }
        else if (ChimieII().IsMatch(u)) { building = "Chimie II"; }
        else if (ChimieI().IsMatch(u)) { building = "Chimie I"; }
        else if (Chimie().IsMatch(u)) { building = "Chimie"; }
        else if (u.Contains("PHYS", StringComparison.Ordinal)) { building = "Physique"; }
        else if (u.EndsWith("-M", StringComparison.Ordinal)) { building = "Bloc M"; }
        else if (Plain().IsMatch(u)) { building = "Bâtiment principal"; }

        int? floor = null;
        if (type != RoomType.Amphi && ThreeDigits().Match(u) is { Success: true } m)
        {
            floor = m.Groups[1].Value[0] - '0';
        }

        return new RoomGuess(building, type, floor);
    }
}

/// <summary>Créneau horaire d'une journée (table periods).</summary>
public sealed record DayPeriod(int Number, TimeOnly Start, TimeOnly End);

/// <summary>Une séance qui occupe des salles un jour donné, du créneau StartPeriod à EndPeriod inclus.</summary>
public sealed record RoomUse(int StartPeriod, int EndPeriod, WeekPattern Weeks, IReadOnlyList<string> RoomKeys);

/// <summary>Ce que l'écran « Salles » doit afficher pour un instant donné.</summary>
public enum RoomDayStatus
{
    /// <summary>Un créneau est en cours (ou commence après une courte pause) : liste des salles libres.</summary>
    Open,

    /// <summary>Avant le premier créneau de la journée.</summary>
    BeforeHours,

    /// <summary>Après le dernier créneau.</summary>
    AfterHours,

    /// <summary>Dimanche (ou jour sans aucun créneau).</summary>
    NoClassDay,

    /// <summary>Hors des dates de validité de l'emploi du temps (examens, vacances).</summary>
    OutOfPeriod,

    /// <summary>Jour sans cours saisi par l'administration (« Vacances d'hiver »…).</summary>
    Closed,

    /// <summary>Aucun emploi du temps importé.</summary>
    NotSynced,
}

/// <summary>Jour ou période sans cours (bornes incluses).</summary>
public sealed record Closure(Guid Id, string Label, DateOnly StartDate, DateOnly EndDate)
{
    public bool Covers(DateOnly date) => date >= StartDate && date <= EndDate;
}

public static class RoomAvailability
{
    /// <summary>
    /// État de la journée et créneau de référence (en cours, ou le prochain s'il ne reste qu'une pause).
    /// Dimanche = 7 en ISO ; EduPage : lundi (1) … samedi (6).
    /// </summary>
    public static (RoomDayStatus Status, DayPeriod? Period, string? ClosureLabel) StateAt(
        DateOnly date, TimeOnly time, DateOnly? validFrom, DateOnly? validTo, IReadOnlyList<DayPeriod> periods, IEnumerable<Closure> closures)
    {
        if (date.DayOfWeek == DayOfWeek.Sunday || periods.Count == 0) return (RoomDayStatus.NoClassDay, null, null);
        if ((validFrom is { } from && date < from) || (validTo is { } to && date > to)) return (RoomDayStatus.OutOfPeriod, null, null);
        if (closures.FirstOrDefault(c => c.Covers(date)) is { } closure) return (RoomDayStatus.Closed, null, closure.Label);

        var ordered = periods.OrderBy(p => p.Start).ToList();
        if (time < ordered[0].Start) return (RoomDayStatus.BeforeHours, ordered[0], null);
        if (time >= ordered[^1].End) return (RoomDayStatus.AfterHours, null, null);
        var current = ordered.FirstOrDefault(p => p.Start <= time && time < p.End) ?? ordered.First(p => p.Start > time);
        return (RoomDayStatus.Open, current, null);
    }

    /// <summary>
    /// Créneaux occupés par salle un jour donné. Une séance commune à plusieurs classes n'existe qu'une fois
    /// (ses salles ne sont comptées qu'une fois) ; une séance de 2 créneaux occupe les deux.
    /// </summary>
    public static IReadOnlyDictionary<string, SortedSet<int>> Occupancy(IEnumerable<RoomUse> uses, WeekLetter week)
    {
        var result = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
        foreach (var use in uses.Where(u => u.Weeks.Includes(week)))
        {
            foreach (var room in use.RoomKeys)
            {
                if (!result.TryGetValue(room, out var set)) result[room] = set = [];
                for (var p = use.StartPeriod; p <= use.EndPeriod; p++) set.Add(p);
            }
        }

        return result;
    }

    public static bool IsFree(IReadOnlyDictionary<string, SortedSet<int>> occupancy, string roomKey, IEnumerable<int> periods) =>
        !occupancy.TryGetValue(roomKey, out var busy) || !periods.Any(busy.Contains);

    /// <summary>
    /// Heure jusqu'à laquelle une salle libre au créneau <paramref name="from"/> le reste : début du prochain créneau
    /// occupé de la journée, ou null si elle reste libre jusqu'à la fin de la journée.
    /// </summary>
    public static TimeOnly? FreeUntil(IReadOnlyDictionary<string, SortedSet<int>> occupancy, string roomKey, DayPeriod from, IReadOnlyList<DayPeriod> periods)
    {
        if (!occupancy.TryGetValue(roomKey, out var busy)) return null;
        var next = periods.Where(p => p.Start > from.Start && busy.Contains(p.Number)).OrderBy(p => p.Start).FirstOrDefault();
        return next?.Start;
    }

    /// <summary>Heure jusqu'à laquelle une salle occupée au créneau <paramref name="at"/> l'est sans interruption.</summary>
    public static TimeOnly BusyUntil(IReadOnlyDictionary<string, SortedSet<int>> occupancy, string roomKey, DayPeriod at, IReadOnlyList<DayPeriod> periods)
    {
        var ordered = periods.OrderBy(p => p.Start).ToList();
        var end = at.End;
        var busy = occupancy.TryGetValue(roomKey, out var set) ? set : [];
        foreach (var p in ordered.Where(p => p.Start > at.Start))
        {
            if (!busy.Contains(p.Number)) break;
            end = p.End;
        }

        return end;
    }

    /// <summary>Un signalement « en fait occupée » ne compte que jusqu'à la fin de son créneau.</summary>
    public static bool ReportActive(DateTimeOffset expiresAt, DateTimeOffset now) => now < expiresAt;

    /// <summary>À partir de 3 signalements de comptes différents, la salle est affichée comme occupée.</summary>
    public const int ReportsToMarkBusy = 3;

    /// <summary>Signalements « en fait occupée » par compte et par jour (anti-abus).</summary>
    public const int DailyReportsPerUser = 10;

    /// <summary>Salles épinglées par compte.</summary>
    public const int MaxFavorites = 20;
}
