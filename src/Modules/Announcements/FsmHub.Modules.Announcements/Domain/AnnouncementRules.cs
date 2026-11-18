using System.Text.RegularExpressions;

namespace FsmHub.Modules.Announcements.Domain;

public static class AnnouncementLimits
{
    public const int TitleMin = 3;
    public const int TitleMax = 150;
    public const int BodyMax = 5000;
    public const int MaxTargets = 20;
    public const int MaxFiles = 5;

    /// <summary>Envois de pièces jointes par jour et par compte.</summary>
    public const int DailyFileUploads = 40;

    public const int MaxPinDays = 30;

    /// <summary>Annonces épinglées affichées en haut du fil (les autres restent à leur place chronologique).</summary>
    public const int MaxPinnedShown = 3;

    /// <summary>Un délégué ne peut avoir qu'une seule annonce épinglée active.</summary>
    public const int MaxActivePinsForDelegate = 1;

    public const int CommentMax = 1000;
    public const int HourlyComments = 30;
    public const int ReportCommentMax = 500;
    public const int FeedPageSize = 20;
}

/// <summary>Classe du lecteur, telle que découpée par EduPage (LSI1ATD2TP1 : LSI, 1, A, 2).</summary>
public sealed record ClassProfile(string? Program, int? Level, string? Section, int? Td, Guid? GroupId)
{
    public static readonly ClassProfile None = new(null, null, null, null, null);
}

/// <summary>Une cible demandée ou stockée (voir <see cref="AnnouncementTarget"/>).</summary>
public sealed record TargetSpec(TargetKind Kind, string? Program, int? Level, string? Section, int? Td, Guid? GroupId);

public static class TargetRules
{
    /// <summary>
    /// La cible concerne-t-elle cette classe ? Les numéros de TD étant uniques dans un niveau (toutes sections
    /// confondues), une cible TD ne compare pas la section.
    /// </summary>
    public static bool Matches(TargetSpec t, ClassProfile c) => t.Kind switch
    {
        TargetKind.Fac => true,
        TargetKind.Filiere => c.Program is not null && t.Program == c.Program,
        TargetKind.Niveau => c.Program is not null && t.Program == c.Program && t.Level == c.Level,
        TargetKind.Section => c.Section is not null && t.Program == c.Program && t.Level == c.Level && t.Section == c.Section,
        TargetKind.Td => c.Td is not null && t.Program == c.Program && t.Level == c.Level && t.Td == c.Td,
        TargetKind.Classe => c.GroupId is not null && t.GroupId == c.GroupId,
        _ => false,
    };

    /// <summary>Libellé court : « Toute la fac », « LSI », « LSI 1 », « LSI 1 · Section A », « LSI 1 · TD 2 », nom de la classe.</summary>
    public static string Label(TargetSpec t, string? className = null) => t.Kind switch
    {
        TargetKind.Fac => "Toute la fac",
        TargetKind.Filiere => t.Program!,
        TargetKind.Niveau => $"{t.Program} {t.Level}",
        TargetKind.Section => $"{t.Program} {t.Level} · Section {t.Section}",
        TargetKind.Td => $"{t.Program} {t.Level} · TD {t.Td}",
        _ => className ?? "Classe",
    };
}

public static class PublishPolicy
{
    public static bool CanPublish(string role) => role is "Admin" or "Enseignant" or "Delegue";

    /// <summary>
    /// Admin : tout. Enseignant : tout sauf « Toute la fac ». Délégué : uniquement une cible qui CONTIENT sa
    /// propre classe (sa classe, son TD, sa section, son niveau), jamais la filière entière ni la fac.
    /// </summary>
    public static bool CanTarget(string role, ClassProfile own, TargetSpec target) => role switch
    {
        "Admin" => true,
        "Enseignant" => target.Kind != TargetKind.Fac,
        "Delegue" => target.Kind is TargetKind.Niveau or TargetKind.Section or TargetKind.Td or TargetKind.Classe
            && TargetRules.Matches(target, own),
        _ => false,
    };

    public static AuthorRole? RoleOf(string role) => role switch
    {
        "Admin" => AuthorRole.Admin,
        "Enseignant" => AuthorRole.Enseignant,
        "Delegue" => AuthorRole.Delegue,
        _ => null,
    };
}

public static class PinRules
{
    /// <summary>
    /// Les 3 annonces épinglées affichées en haut du fil : rôle de l'auteur (Admin, puis Enseignant, puis Délégué),
    /// puis la plus récente d'abord. Les autres épinglées restent dans le fil, à leur date.
    /// </summary>
    public static IReadOnlyList<Announcement> SelectShown(IEnumerable<Announcement> visible, DateTimeOffset now) =>
        visible.Where(a => a.Status == AnnouncementStatus.Visible && a.IsPinnedAt(now))
            .OrderBy(a => a.AuthorRole)
            .ThenByDescending(a => a.CreatedAt)
            .Take(AnnouncementLimits.MaxPinnedShown)
            .ToList();
}

public static partial class AnnouncementText
{
    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();

    /// <summary>Fins de ligne unifiées, espaces en fin de texte retirés, au plus une ligne vide d'affilée.</summary>
    public static string Normalize(string? text) =>
        BlankLines().Replace((text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim(), "\n\n");
}

public static class AuthorNames
{
    /// <summary>« Yasmine B. » pour un étudiant ou un délégué, nom complet pour un enseignant ou l'administration.</summary>
    public static string Display(string firstName, string lastName, string role) =>
        role is "Admin" or "Enseignant" || string.IsNullOrWhiteSpace(lastName)
            ? $"{firstName} {lastName}".Trim()
            : $"{firstName} {char.ToUpperInvariant(lastName.Trim()[0])}.";
}
