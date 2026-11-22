using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FsmHub.Modules.Network.Domain;

public static class NetworkLimits
{
    public const int BioMax = 300;
    public const int TagsMax = 15;
    public const int TagMax = 30;
    public const int LinkMax = 200;
    public const int HandleMax = 60;
    public const int MessageMax = 200;
    public const int PostBodyMax = 3000;
    public const int CommentMax = 1000;
    public const int ImagesMax = 10;
    public const int ReasonMax = 500;

    public const int RequestsPerDay = 50;
    public const int PendingMax = 300;
    public static readonly TimeSpan DeclineCooldown = TimeSpan.FromDays(30);
    public static readonly TimeSpan RequestLifetime = TimeSpan.FromDays(90);

    public const int PostsPerHour = 10;
    public const int CommentsPerHour = 30;

    /// <summary>Compte vérifié depuis moins de 24 h : 3 publications sur 24 h au plus.</summary>
    public const int NewAccountPostsPerDay = 3;

    public static readonly TimeSpan NewAccountWindow = TimeSpan.FromHours(24);

    public const int PageSize = 20;
    public const int SuggestionsMax = 20;

    /// <summary>Tailles servies : photo 96 (listes) et 400 (profil) ; bannière 600×200 et 1 500×500 ; images 640 et 1 280.</summary>
    public const int AvatarSmall = 96;

    public const int AvatarLarge = 400;
    public const int BannerSmall = 600;
    public const int BannerLarge = 1500;
    public const int ImageSmall = 640;
    public const int ImageLarge = 1280;
}

public static partial class NetworkRules
{
    /// <summary>Paire ordonnée (le plus petit identifiant d'abord) : une seule connexion ou demande ouverte par paire.</summary>
    public static (Guid Low, Guid High) Pair(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);

    /// <summary>Le lecteur voit-il la liste des connexions de ce profil ?</summary>
    public static bool CanSeeConnections(ConnectionsVisibility visibility, bool isSelf, bool isConnected, bool isAdmin = false) =>
        isSelf || isAdmin || visibility switch
        {
            ConnectionsVisibility.TousLesComptes => true,
            ConnectionsVisibility.MesConnexions => isConnected,
            _ => false,
        };

    /// <summary>Base de l'adresse du profil : « yasmine-verifiee » (minuscules, sans accents).</summary>
    public static string HandleBase(string firstName, string lastName)
    {
        var text = $"{firstName} {lastName}".Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(ch));
            }
        }

        var slug = NonAlphanumeric().Replace(builder.ToString(), "-").Trim('-');
        if (slug.Length > NetworkLimits.HandleMax - 4)
        {
            slug = slug[..(NetworkLimits.HandleMax - 4)].TrimEnd('-');
        }

        return slug.Length == 0 ? "membre" : slug;
    }

    /// <summary>Compétences : espaces superflus retirés, doublons (sans casse) supprimés, 15 au plus de 30 caractères.</summary>
    public static IReadOnlyList<string>? NormalizeTags(IEnumerable<string>? tags, out string? error)
    {
        error = null;
        var result = new List<string>();
        foreach (var raw in tags ?? [])
        {
            var tag = MultipleSpaces().Replace(raw ?? string.Empty, " ").Trim();
            if (tag.Length == 0 || result.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            if (tag.Length > NetworkLimits.TagMax)
            {
                error = $"Une compétence fait {NetworkLimits.TagMax} caractères au plus.";
                return null;
            }

            result.Add(tag);
        }

        if (result.Count > NetworkLimits.TagsMax)
        {
            error = $"{NetworkLimits.TagsMax} compétences au plus.";
            return null;
        }

        return result;
    }

    /// <summary>
    /// Lien du profil : https uniquement, sans identifiants ni port. LinkedIn et GitHub : leur domaine officiel.
    /// Vide : null (lien retiré). Retourne false si le lien est refusé.
    /// </summary>
    public static bool TryNormalizeLink(string? value, LinkKind kind, out string? link)
    {
        link = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var text = value.Trim();
        if (text.Length > NetworkLimits.LinkMax || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort || uri.Host.Length == 0)
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        var allowed = kind switch
        {
            LinkKind.LinkedIn => host is "linkedin.com" || host.EndsWith(".linkedin.com", StringComparison.Ordinal),
            LinkKind.GitHub => host is "github.com" or "www.github.com",
            _ => host.Contains('.'),
        };
        if (!allowed)
        {
            return false;
        }

        link = uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.PathAndQuery | UriComponents.Fragment, UriFormat.UriEscaped);
        return true;
    }

    /// <summary>« LEEA · 1re année » : filière et niveau, jamais la classe exacte.</summary>
    public static string? ClassLabel(string? program, int? level) =>
        program is null ? null : level is { } l ? $"{program} · {(l == 1 ? "1re" : $"{l}e")} année" : program;

    /// <summary>Compte vérifié depuis moins de 24 h : 3 publications sur 24 h au plus.</summary>
    public static bool IsNewAccount(DateTimeOffset? verifiedAt, DateTimeOffset now) =>
        verifiedAt is { } at && now - at < NetworkLimits.NewAccountWindow;

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpaces();
}

public enum LinkKind
{
    LinkedIn,
    GitHub,
    Website,
}

/// <summary>Liens vidéo acceptés : domaines officiels YouTube et Facebook uniquement (lecteur chargé au clic).</summary>
public static partial class VideoLinks
{
    [GeneratedRegex(@"^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YouTubeId();

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex SafeSegment();

    private static readonly HashSet<string> YouTubeHosts = ["youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com"];
    private static readonly HashSet<string> FacebookHosts = ["facebook.com", "www.facebook.com", "m.facebook.com", "web.facebook.com"];

    /// <summary>(« YouTube », identifiant) ou (« Facebook », adresse https normalisée) ; null sinon.</summary>
    public static (string Source, string Ref)? Parse(string? url)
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
            return segments.Length >= 1 && YouTubeId().IsMatch(segments[0]) ? ("YouTube", segments[0]) : null;
        }

        if (YouTubeHosts.Contains(host))
        {
            string? id = segments.Length switch
            {
                >= 1 when segments[0] == "watch" => query["v"],
                >= 2 when segments[0] is "shorts" or "embed" or "live" => segments[1],
                _ => null,
            };
            return id is not null && YouTubeId().IsMatch(id) ? ("YouTube", id) : null;
        }

        if (host == "fb.watch")
        {
            return segments.Length == 1 && SafeSegment().IsMatch(segments[0]) ? ("Facebook", $"https://fb.watch/{segments[0]}/") : null;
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
            return ("Facebook", $"https://www.facebook.com{path}{suffix}");
        }

        return null;
    }
}
