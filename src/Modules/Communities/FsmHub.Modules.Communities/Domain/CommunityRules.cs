using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FsmHub.Modules.Communities.Domain;

public static class CommunityLimits
{
    public const int NameMin = 3;
    public const int NameMax = 80;
    public const int DescriptionMax = 2000;
    public const int ContactMax = 200;
    public const int PositionMax = 60;
    public const int MaxGroupsCreated = 10;
    public const int MaxPendingClubRequests = 3;
    public const int DailyInvitations = 50;
    public static readonly TimeSpan RejoinCooldown = TimeSpan.FromDays(30);
    public static readonly TimeSpan EscalateAfter = TimeSpan.FromHours(72);
    public const int PostBodyMax = 5000;
    public const int MaxImages = 10;

    /// <summary>Images envoyées : grand côté en pixels (WebP). Logo d'un club ou image d'un groupe : 400 px.</summary>
    public const int ImageMax = 1280;
    public const int LogoMax = 400;
    public const int HourlyPosts = 20;
    public const int SearchMinChars = 3;
    public const int SearchMaxResults = 10;
    public const int HourlySearches = 30;
    public const long VideoMaxBytes = 200L * 1024 * 1024;
    public const int VideoMaxSeconds = 120;
    public const long DefaultVideoQuotaBytes = 5L * 1024 * 1024 * 1024;
    public static readonly TimeSpan FailedRawRetention = TimeSpan.FromHours(24);
    public static readonly TimeSpan MediaUrlValidity = TimeSpan.FromMinutes(30);
    public const int VideoMaxAttempts = 2;
    public const int EventPlaceMax = 160;
}

public static partial class CommunityNames
{
    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    /// <summary>Clé d'unicité : sans accents, sans casse, ponctuation et espaces réduits (« Club Échecs » = « club echecs »).</summary>
    public static string Key(string name)
    {
        var builder = new StringBuilder();
        foreach (var c in name.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(char.ToLowerInvariant(c));
        }

        return NonAlphanumeric().Replace(builder.ToString().Normalize(NormalizationForm.FormC), " ").Trim();
    }

    /// <summary>Adresse lisible : « club-echecs ».</summary>
    public static string Slug(string name)
    {
        var slug = Key(name).Replace(' ', '-');
        return slug.Length == 0 ? "club" : slug.Length > 60 ? slug[..60].TrimEnd('-') : slug;
    }
}

/// <summary>Droits dans un club ou un groupe, toujours calculés à partir de la base (jamais du JWT seul).</summary>
public static class CommunityPolicy
{
    public static bool CanManage(CommunityRole role) => role is CommunityRole.Admin or CommunityRole.Responsable;

    /// <summary>Club : rédacteurs, admins, responsable. Groupe : tous les membres confirmés.</summary>
    public static bool CanPublish(CommunityKind kind, CommunityRole role, Membership membership) =>
        kind == CommunityKind.Club ? role != CommunityRole.Aucun : membership == Membership.Confirme;

    /// <summary>Club actif : tous les comptes vérifiés. Groupe : membres confirmés seulement.</summary>
    public static bool CanSeeContent(CommunityKind kind, Membership membership) =>
        kind == CommunityKind.Club || membership == Membership.Confirme;

    /// <summary>Le responsable (ou créateur) et le dernier administrateur doivent transférer leur rôle avant de partir.</summary>
    public static bool MustTransferBeforeLeaving(CommunityRole role, int otherManagers) =>
        role == CommunityRole.Responsable || (role == CommunityRole.Admin && otherManagers == 0);
}

/// <summary>Liens vidéo acceptés : domaines officiels YouTube et Facebook uniquement.</summary>
public static partial class VideoLinks
{
    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YouTubeId();

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeSegment();

    private static readonly HashSet<string> YouTubeHosts = ["youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com"];
    private static readonly HashSet<string> FacebookHosts = ["facebook.com", "www.facebook.com", "m.facebook.com", "web.facebook.com"];

    /// <summary>
    /// YouTube : watch?v=, youtu.be/, /shorts/, /embed/, /live/ → identifiant de 11 caractères.
    /// Facebook : …/videos/…, /watch/?v=, /reel/…, fb.watch/… → adresse https normalisée.
    /// Null si le lien n'est pas une vidéo d'un domaine officiel.
    /// </summary>
    public static (VideoProvider Provider, string Ref)? Parse(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http") || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort)
        {
            return null;
        }

        var host = uri.Host.ToLowerInvariant();
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);

        if (host == "youtu.be")
        {
            return segments.Length >= 1 && YouTubeId().IsMatch(segments[0]) ? (VideoProvider.YouTube, segments[0]) : null;
        }

        if (YouTubeHosts.Contains(host))
        {
            string? id = segments.Length switch
            {
                >= 1 when segments[0] == "watch" => query["v"],
                >= 2 when segments[0] is "shorts" or "embed" or "live" => segments[1],
                _ => null,
            };
            return id is not null && YouTubeId().IsMatch(id) ? (VideoProvider.YouTube, id) : null;
        }

        if (host == "fb.watch")
        {
            return segments.Length == 1 && SafeSegment().IsMatch(segments[0]) ? (VideoProvider.Facebook, $"https://fb.watch/{segments[0]}/") : null;
        }

        if (FacebookHosts.Contains(host))
        {
            var isVideo = (segments.Length >= 3 && segments[1] == "videos" && segments.All(s => SafeSegment().IsMatch(s)))
                || (segments.Length == 2 && segments[0] == "reel" && SafeSegment().IsMatch(segments[1]))
                || (segments.Length == 1 && segments[0] == "watch" && query["v"] is { } v && SafeSegment().IsMatch(v));
            if (!isVideo)
            {
                return null;
            }

            var path = "/" + string.Join('/', segments);
            var suffix = segments[0] == "watch" ? $"/?v={query["v"]}" : "/";
            return (VideoProvider.Facebook, $"https://www.facebook.com{path}{suffix}");
        }

        return null;
    }
}

public static class PersonNames
{
    /// <summary>« Yasmine B. » pour un étudiant, nom complet pour un enseignant ou l'administration.</summary>
    public static string Display(string firstName, string lastName, string role) =>
        role is "Admin" or "Enseignant" || string.IsNullOrWhiteSpace(lastName)
            ? $"{firstName} {lastName}".Trim()
            : $"{firstName} {char.ToUpperInvariant(lastName.Trim()[0])}.";
}
