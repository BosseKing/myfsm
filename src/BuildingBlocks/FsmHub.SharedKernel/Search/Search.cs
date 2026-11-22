using System.Globalization;
using System.Text;

namespace FsmHub.SharedKernel.Search;

/// <summary>Types de résultats de la recherche globale (ordre d'affichage).</summary>
public enum SearchType
{
    Personnes,
    Communautes,
    Ressources,
    Annonces,
    Publications,
    Salles,
}

/// <summary>
/// Un résultat, prêt à afficher.<br/>
/// Id : identifiant (ou clé de salle) ; Url : page à ouvrir dans l'application.<br/>
/// ImageUrl : photo d'une personne (/media, cookie média) ou logo d'un club (signé) ; null : initiales ou icône.<br/>
/// Badge : « Enseignant », « Groupe secret », « Expirée »… ; Excerpt : court extrait autour du terme trouvé.
/// </summary>
public sealed record SearchHit(
    SearchType Type,
    string Id,
    string Title,
    string? Subtitle,
    string Url,
    string? ImageUrl,
    string? Badge,
    string? Excerpt,
    DateTimeOffset? Date);

/// <summary>Recherche demandée par un compte : chaque module applique SES règles d'accès pour ce compte.</summary>
public sealed record SearchRequest(Guid ViewerId, string Text, int Skip, int Take);

/// <summary>HasMore : il existe d'autres résultats après ceux-ci.</summary>
public sealed record SearchResults(IReadOnlyList<SearchHit> Items, bool HasMore)
{
    public static readonly SearchResults Empty = new([], false);
}

/// <summary>
/// Recherche dans les données d'un module, avec les droits du module : un contenu que le compte ne peut pas voir
/// ailleurs n'apparaît jamais ici. Les termes recherchés ne sont jamais journalisés.
/// </summary>
public interface ISearchProvider
{
    SearchType Type { get; }

    Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default);

    /// <summary>Nombre de résultats, plafonné à <paramref name="cap"/> (affiché « 99+ » au-delà).</summary>
    Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default);
}

/// <summary>Mise en forme commune des termes recherchés.</summary>
public static class SearchText
{
    public const int MaxLength = 100;

    /// <summary>Minuscules, sans accents, un seul espace entre les mots (100 caractères au plus).</summary>
    public static string Normalize(string? text)
    {
        var folded = Fold(text);
        return folded.Length > MaxLength ? folded[..MaxLength].TrimEnd() : folded;
    }

    /// <summary>Comme <see cref="Normalize"/>, sans limite de longueur (textes à parcourir).</summary>
    private static string Fold(string? text)
    {
        var builder = new StringBuilder();
        var space = false;
        foreach (var c in (text ?? string.Empty).Trim().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                space = builder.Length > 0;
                continue;
            }

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    /// <summary>
    /// Requête plein texte : « Algèbre TD » → « algebre &amp; td:* » (sans accents, caractères spéciaux retirés,
    /// tous les mots requis, le dernier pris comme préfixe pour les suggestions pendant la frappe). Null si vide.
    /// </summary>
    public static string? PrefixTsQuery(string? text)
    {
        var words = Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => new string(w.Where(char.IsLetterOrDigit).ToArray()))
            .Where(w => w.Length > 0).Take(8).ToList();
        if (words.Count == 0)
        {
            return null;
        }

        words[^1] += ":*";
        return string.Join(" & ", words);
    }

    /// <summary>Motif LIKE « %texte% » (caractères spéciaux de LIKE neutralisés).</summary>
    public static string ContainsPattern(string normalized) =>
        "%" + normalized.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    /// <summary>Extrait d'environ <paramref name="length"/> caractères autour du premier mot trouvé (Markdown retiré).</summary>
    public static string? Excerpt(string? body, string text, int length = 160)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        // Liens Markdown « [texte](adresse) » : seul le texte reste ; puis gras, titres et puces retirés.
        var unlinked = System.Text.RegularExpressions.Regex.Replace(body, @"\[([^\]]*)\]\([^)]*\)", "$1");
        var plain = string.Join(' ', unlinked.Replace("**", string.Empty).Replace("__", string.Empty).Replace("#", string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(w => w is not ("-" or "*")));
        var folded = Fold(plain);
        var first = Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        var at = first.Length == 0 ? -1 : folded.IndexOf(first, StringComparison.Ordinal);
        // Normalize garde la même longueur sauf espaces multiples, déjà réduits : positions alignées.
        var start = at <= 40 ? 0 : at - 40;
        if (start >= plain.Length)
        {
            start = 0;
        }

        var end = Math.Min(plain.Length, start + length);
        return (start > 0 ? "…" : string.Empty) + plain[start..end].Trim() + (end < plain.Length ? "…" : string.Empty);
    }
}
