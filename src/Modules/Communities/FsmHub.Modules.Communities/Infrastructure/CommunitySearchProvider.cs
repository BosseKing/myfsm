using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>
/// Clubs actifs et groupes actifs : visibles pour tous les comptes vérifiés, secrets seulement pour leurs membres
/// confirmés. Nom sans accents (trigrammes : correspondance partielle et fautes de frappe) et description (plein texte).
/// </summary>
internal sealed class CommunitySearchProvider(CommunitiesDbContext db, CommunityService communities) : ISearchProvider
{
    public SearchType Type => SearchType.Communautes;

    public async Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        var rows = await RowsAsync(request, request.Skip, request.Take + 1, cancellationToken);
        if (rows.Count == 0)
        {
            return SearchResults.Empty;
        }

        var ids = rows.Take(request.Take).Select(r => r.Id).ToList();
        var found = await db.Communities.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var hits = new List<SearchHit>();
        foreach (var id in ids.Where(found.ContainsKey))
        {
            var c = found[id];
            var club = c.Kind == CommunityKind.Club;
            hits.Add(new SearchHit(SearchType.Communautes, c.Id.ToString(), c.Name,
                club ? "Club" + (c.Category is { } cat ? $" · {cat}" : string.Empty) + $" · {c.FollowerCount} abonné{(c.FollowerCount > 1 ? "s" : "")}"
                     : $"Groupe · {c.MemberCount} membre{(c.MemberCount > 1 ? "s" : "")}",
                $"{(club ? "/clubs" : "/groupes")}/{c.Slug}", await communities.ImageUrlAsync(c.ImageId, cancellationToken),
                c.Visibility == GroupVisibility.Secret ? "Groupe secret" : null, SearchText.Excerpt(c.Description, request.Text, 120), null));
        }

        return new SearchResults(hits, rows.Count > request.Take);
    }

    public async Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default) =>
        (await RowsAsync(request, 0, cap, cancellationToken)).Count;

    private async Task<List<Row>> RowsAsync(SearchRequest request, int skip, int take, CancellationToken ct)
    {
        var ts = SearchText.PrefixTsQuery(request.Text);
        var key = CommunityNames.Key(request.Text);
        if (ts is null || key.Length == 0 || take <= 0)
        {
            return [];
        }

        try
        {
            await communities.CallerAsync(request.ViewerId, ct); // compte vérifié et actif, sinon 403
        }
        catch (CommunityException)
        {
            return [];
        }

        var like = SearchText.ContainsPattern(key);
        var viewer = request.ViewerId;
        return await db.Database.SqlQuery<Row>($"""
            SELECT c.id,
                   (word_similarity({key}, c.name_key) + ts_rank(c.search_vector, to_tsquery('french', {ts})))::float8 AS score
            FROM communities.communities c
            WHERE c.status = 'Actif'
              AND (c.kind = 'Club' OR c.visibility = 'Visible'
                   OR EXISTS (SELECT 1 FROM communities.community_people p
                              WHERE p.community_id = c.id AND p.user_id = {viewer} AND p.membership = 'Confirme'))
              AND ({key} <% c.name_key OR c.name_key LIKE {like} OR c.search_vector @@ to_tsquery('french', {ts}))
            ORDER BY score DESC, c.name, c.id
            OFFSET {skip} LIMIT {take}
            """).ToListAsync(ct);
    }

    private sealed record Row(Guid Id, double Score);
}
