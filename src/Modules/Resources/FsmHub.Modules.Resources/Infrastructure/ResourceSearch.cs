using System.Globalization;
using System.Text;
using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>
/// Liste et recherche plein texte PostgreSQL (titre, matière, description), sur les ressources visibles.
/// Chaque mot recherché est pris comme préfixe (« alg » trouve « algèbre ») et tous doivent être présents.
/// </summary>
internal sealed class ResourceSearch(ResourcesDbContext db) : IResourceSearch
{
    public async Task<(IReadOnlyList<Resource> Items, int Total)> SearchAsync(ResourceQuery query, CancellationToken cancellationToken)
    {
        var q = db.Resources.AsNoTracking().Include(r => r.File).Where(r => r.Status == ResourceStatus.Visible);
        if (query.Program is not null) q = q.Where(r => r.Program == query.Program);
        if (query.Level is not null) q = q.Where(r => r.Level == query.Level);
        if (query.Subject is not null) q = q.Where(r => r.SubjectKey == query.Subject);
        if (query.Type is not null) q = q.Where(r => r.Type == query.Type);

        var tsQuery = ToPrefixQuery(query.Q);
        if (tsQuery is not null)
        {
            q = q.Where(r => EF.Property<NpgsqlTsVector>(r, "SearchVector").Matches(EF.Functions.ToTsQuery("french", tsQuery)));
        }

        var total = await q.CountAsync(cancellationToken);
        q = query.Sort == "downloads"
            ? q.OrderByDescending(r => r.DownloadCount).ThenByDescending(r => r.CreatedAt)
            : tsQuery is not null
                ? q.OrderByDescending(r => EF.Property<NpgsqlTsVector>(r, "SearchVector").Rank(EF.Functions.ToTsQuery("french", tsQuery)))
                    .ThenByDescending(r => r.CreatedAt)
                : q.OrderByDescending(r => r.CreatedAt);

        var items = await q.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    /// <summary>« Algèbre TD » → « algebre:* &amp; td:* » (sans accents, caractères spéciaux retirés).</summary>
    internal static string? ToPrefixQuery(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var terms = new List<string>();
        foreach (var raw in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(8))
        {
            var builder = new StringBuilder();
            foreach (var c in raw.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                }
            }

            if (builder.Length > 0)
            {
                terms.Add(builder + ":*");
            }
        }

        return terms.Count == 0 ? null : string.Join(" & ", terms);
    }
}
