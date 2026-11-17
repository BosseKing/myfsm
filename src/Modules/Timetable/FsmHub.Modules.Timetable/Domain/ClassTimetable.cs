using System.Globalization;
using System.Text.RegularExpressions;

namespace FsmHub.Modules.Timetable.Domain;

/// <summary>Semaines où une séance a lieu : toutes, ou seulement la semaine A ou B (alternance EduPage).</summary>
public enum WeekPattern
{
    All,
    A,
    B,
}

/// <summary>Lettre d'une semaine du calendrier dans l'alternance A / B.</summary>
public enum WeekLetter
{
    A,
    B,
}

/// <summary>Créneau horaire (table periods), ex : n° 1 = 08:30-10:00.</summary>
public sealed record TimetablePeriod(int Number, TimeOnly Start, TimeOnly End);

/// <summary>Une classe concernée par une séance, avec son sous-groupe éventuel (« Groupe 1 »).</summary>
public sealed record SessionClass(string ClassEdupageId, string? Subgroup);

/// <summary>
/// Séance placée dans la semaine type. Une séance commune à plusieurs classes (cours magistral)
/// n'existe qu'une fois et liste toutes ses classes dans <see cref="Classes"/>.
/// </summary>
public sealed record TimetableSession(
    string EdupageCardId,
    string EdupageLessonId,
    int Day,
    int StartPeriod,
    int EndPeriod,
    TimeOnly Start,
    TimeOnly End,
    WeekPattern Weeks,
    string Subject,
    string? Kind,
    IReadOnlyList<string> Teachers,
    IReadOnlyList<string> Rooms,
    IReadOnlyList<SessionClass> Classes);

/// <summary>Emploi du temps complet construit à partir d'EduPage (toutes classes).</summary>
public sealed record BuiltTimetable(
    IReadOnlyList<TimetablePeriod> Periods,
    IReadOnlyList<TimetableSession> Sessions,
    DateOnly? ValidFrom,
    DateOnly? ValidTo);

public static partial class SessionNaming
{
    // « Algèbre1 CR », « Algèbre génerale … cr », « Systèmes D'Exploitation 1 TP »
    [GeneratedRegex(@"^(?<subject>.*?)[\s\-_]+(?<kind>CR|TD|TP)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KindSuffix();

    /// <summary>Sépare le type de séance (CR, TD, TP) du nom de la matière ; type null s'il n'est pas indiqué.</summary>
    public static (string Subject, string? Kind) Split(string rawName)
    {
        var name = Collapse(rawName);
        var match = KindSuffix().Match(name);
        return match.Success && match.Groups["subject"].Value.Length > 0
            ? (match.Groups["subject"].Value, match.Groups["kind"].Value.ToUpperInvariant())
            : (name, null);
    }

    public static string Collapse(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

public static class WeekPatterns
{
    /// <summary>Masque EduPage des semaines : « 10 » = A, « 01 » = B, « 11 » (ou vide) = toutes.</summary>
    public static WeekPattern Parse(string? mask)
    {
        if (string.IsNullOrEmpty(mask) || mask.All(c => c == '1') || mask.All(c => c == '0'))
        {
            return WeekPattern.All;
        }

        return mask[0] == '1' ? WeekPattern.A : WeekPattern.B;
    }

    public static bool Includes(this WeekPattern pattern, WeekLetter letter) =>
        pattern == WeekPattern.All || (pattern == WeekPattern.A) == (letter == WeekLetter.A);
}

/// <summary>
/// Alternance des semaines A / B. EduPage ne publie pas quelle semaine du calendrier est la semaine A :
/// par convention la semaine (lundi) où commence la validité de l'emploi du temps est la semaine A,
/// l'admin pouvant inverser l'alternance.
/// </summary>
public static class WeekParity
{
    public static DateOnly MondayOf(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>
    /// Lundi de la première semaine de cours : si la validité commence un dimanche (ex : 13/09/2026),
    /// c'est la semaine suivante, puisqu'il n'y a pas cours le dimanche.
    /// </summary>
    public static DateOnly FirstTeachingMonday(DateOnly validFrom) =>
        MondayOf(validFrom.DayOfWeek == DayOfWeek.Sunday ? validFrom.AddDays(1) : validFrom);

    public static WeekLetter Of(DateOnly date, DateOnly anchor, bool inverted)
    {
        var weeks = (MondayOf(date).DayNumber - MondayOf(anchor).DayNumber) / 7;
        var even = ((weeks % 2) + 2) % 2 == 0; // semaines avant l'ancre : modulo positif
        return even != inverted ? WeekLetter.A : WeekLetter.B;
    }
}

public static partial class TimetableValidity
{
    [GeneratedRegex(@"(\d{1,2}/\d{1,2}/\d{4})\s*[-–]\s*(\d{1,2}/\d{1,2}/\d{4})")]
    private static partial Regex Range();

    /// <summary>Lit « Validité: 13/09/2026-31/12/2026 » (texte imprimé sous l'emploi du temps EduPage).</summary>
    public static (DateOnly From, DateOnly To)? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var match = Range().Match(text);
        if (!match.Success
            || !DateOnly.TryParseExact(match.Groups[1].Value, "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
            || !DateOnly.TryParseExact(match.Groups[2].Value, "d/M/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to)
            || to < from)
        {
            return null;
        }

        return (from, to);
    }
}

/// <summary>Décision du garde-fou sur un nouvel emploi du temps.</summary>
public sealed record TimetableGuardDecision(bool Accepted, string? Reason);

/// <summary>
/// Garde-fou : un import vide, ou qui perd plus de la moitié des séances de la version en vigueur,
/// n'est pas appliqué automatiquement (EduPage en cours de saisie, réponse tronquée…). L'admin voit
/// les chiffres et peut forcer son application.
/// </summary>
public static class TimetableImportGuard
{
    public const double MinRatio = 0.5;

    public static TimetableGuardDecision Evaluate(int newSessions, int? currentSessions)
    {
        if (newSessions == 0)
        {
            return new(false, "L'emploi du temps EduPage ne contient aucune séance.");
        }

        if (currentSessions is > 0 && newSessions < currentSessions.Value * MinRatio)
        {
            return new(false,
                $"Nombre de séances en forte baisse : {currentSessions} → {newSessions} (moins de {MinRatio:P0} de la version en vigueur).");
        }

        return new(true, null);
    }
}
