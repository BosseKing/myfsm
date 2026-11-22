using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Resources.Domain;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>
/// Ressources visibles (même règle que la page Ressources : toutes filières), pour les comptes vérifiés seulement.
/// Plein texte sur le titre, la matière et la description (index existant), le dernier mot pris comme préfixe.
/// </summary>
internal sealed class ResourceSearchProvider(ResourcesDbContext db, IUserDirectory users) : ISearchProvider
{
    public SearchType Type => SearchType.Ressources;

    private static readonly Dictionary<ResourceType, string> TypeLabels = new()
    {
        [ResourceType.Cours] = "Cours", [ResourceType.Resume] = "Résumé", [ResourceType.TD] = "TD", [ResourceType.TP] = "TP",
        [ResourceType.Examen] = "Examen", [ResourceType.Corrige] = "Corrigé", [ResourceType.Autre] = "Autre",
    };

    public async Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = await QueryAsync(request, cancellationToken);
        if (query is null)
        {
            return SearchResults.Empty;
        }

        var ts = SearchText.PrefixTsQuery(request.Text)!;
        var rows = await query
            .OrderByDescending(r => EF.Property<NpgsqlTsVector>(r, "SearchVector").Rank(EF.Functions.ToTsQuery("french", ts)))
            .ThenByDescending(r => r.CreatedAt)
            .Skip(request.Skip).Take(request.Take + 1)
            .Select(r => new { r.Id, r.Title, r.Type, r.SubjectName, r.Program, r.Level, r.Description, r.CreatedAt })
            .ToListAsync(cancellationToken);
        var hits = rows.Take(request.Take).Select(r => new SearchHit(SearchType.Ressources, r.Id.ToString(), r.Title,
            $"{TypeLabels[r.Type]} · {r.SubjectName} · {r.Program} {r.Level}", $"/ressources/{r.Id}", null, null,
            SearchText.Excerpt(r.Description, request.Text, 120), r.CreatedAt)).ToList();
        return new SearchResults(hits, rows.Count > request.Take);
    }

    public async Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default)
    {
        var query = await QueryAsync(request, cancellationToken);
        return query is null ? 0 : await query.Take(cap).CountAsync(cancellationToken);
    }

    private async Task<IQueryable<Resource>?> QueryAsync(SearchRequest request, CancellationToken ct)
    {
        var ts = SearchText.PrefixTsQuery(request.Text);
        var me = await users.FindAsync(request.ViewerId, ct);
        if (ts is null || me is not { IsActive: true, IsVerified: true })
        {
            return null; // ressources réservées aux comptes vérifiés
        }

        return db.Resources.AsNoTracking()
            .Where(r => r.Status == ResourceStatus.Visible)
            .Where(r => EF.Property<NpgsqlTsVector>(r, "SearchVector").Matches(EF.Functions.ToTsQuery("french", ts)));
    }
}
