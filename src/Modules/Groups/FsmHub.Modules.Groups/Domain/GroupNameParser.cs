using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace FsmHub.Modules.Groups.Domain;

/// <summary>
/// Composantes d'un nom de classe EduPage, ex : LEEA1ATD1TP2 = filière LEEA, niveau 1, section A, TD 1, TP 2.
/// Section : lettre majuscule (A, B, C) ou parcours en minuscules (info, maths).
/// </summary>
public sealed record ParsedGroupName(string Program, int Level, string? Section, int? Td, int? Tp);

/// <summary>
/// Découpe un nom court de classe EduPage : FILIÈRE + NIVEAU [+ SECTION] [+ TDn | Gn] [+ TPn].
/// Formats réels relevés sur fsm.edupage.org (novembre 2026) :
/// <list type="bullet">
/// <item>Licences : LEEA1TD1TP1, LPE3 TD1TP2 (espace), LEEA1BTD5TP09 (zéro initial)</item>
/// <item>Section A/B/C : LEEA1ATD1TP1, LGLSI3-A-TD1TP1, LBDAD1-ATD1TP1</item>
/// <item>Masters : MPISI1-TD1-TP1, MPAPCE1-TD1TP1, MPITC2, MRMA1 (sans TD/TP)</item>
/// <item>Cycle préparatoire : MP1-G1, PC2-G2 — le groupe Gn est rangé dans Td</item>
/// <item>Parcours : MPSD1-pinfo, MPSD1-pmaths — le parcours (« info », « maths ») est rangé dans Section</item>
/// </list>
/// Les espaces, tirets et la casse sont ignorés. Hors format (stocké sans découpage) : RECHERCHE.
/// </summary>
public static partial class GroupNameParser
{
    // Section : une lettre (A, B, C…) OU « P » + nom de parcours (3 lettres ou plus).
    [GeneratedRegex(
        @"^(?<program>[A-Z]+)(?<level>[1-9])(?:(?<section>[A-Z])|P(?<track>[A-Z]{3,}?))?(?:(?:TD|G)(?<td>\d{1,2}))?(?:TP(?<tp>\d{1,2}))?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    [GeneratedRegex(@"[\s\-_]+")]
    private static partial Regex Separators();

    public static string Normalize(string name) => Separators().Replace(name, string.Empty).ToUpperInvariant();

    public static bool TryParse(string? name, [NotNullWhen(true)] out ParsedGroupName? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var match = Pattern().Match(Normalize(name));
        if (!match.Success)
        {
            return false;
        }

        var section = match.Groups["section"];
        var track = match.Groups["track"];
        parsed = new ParsedGroupName(
            match.Groups["program"].Value,
            int.Parse(match.Groups["level"].Value),
            section.Success ? section.Value : track.Success ? track.Value.ToLowerInvariant() : null,
            ParseOptional(match.Groups["td"]),
            ParseOptional(match.Groups["tp"]));
        return true;
    }

    private static int? ParseOptional(Group group) => group.Success ? int.Parse(group.Value) : null;
}
