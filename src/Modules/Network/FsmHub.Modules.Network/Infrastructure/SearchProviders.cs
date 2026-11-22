using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace FsmHub.Modules.Network.Infrastructure;

/// <summary>
/// Personnes : comptes vérifiés et actifs, hors administration, hors « Ne pas apparaître dans les recherches »,
/// hors blocages dans les deux sens (et hors soi-même). Réservé aux comptes vérifiés. Connexions puis classe en tête.
/// </summary>
internal sealed class PeopleSearchProvider(People people, IUserDirectory users) : ISearchProvider
{
    public SearchType Type => SearchType.Personnes;

    public async Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        if (await QueryAsync(request, request.Skip, request.Take + 1, cancellationToken) is not { } found)
        {
            return SearchResults.Empty;
        }

        var (rows, connections, hidden) = found;
        var shown = rows.Take(request.Take).ToList();
        var cards = await people.CardsAsync(request.ViewerId, shown.Select(r => r.Id), cancellationToken, hidden);
        var hits = shown.Where(r => cards.TryGetValue(r.Id, out var c) && c.Handle is not null).Select(r =>
        {
            var card = cards[r.Id];
            return new SearchHit(SearchType.Personnes, r.Id.ToString(), card.Name,
                card.Role == "Enseignant" ? "Enseignant" : card.ClassLabel, $"/membres/{card.Handle}", card.AvatarUrl,
                connections.Contains(r.Id) ? "Connexion" : card.Role == "Enseignant" ? "Enseignant" : null, null, null);
        }).ToList();
        return new SearchResults(hits, rows.Count > request.Take);
    }

    public async Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default)
    {
        var context = await ContextAsync(request.ViewerId, cancellationToken);
        return context is null ? 0 : await users.CountPeopleAsync(Query(request.Text, context.Value, 0, cap), cap, cancellationToken);
    }

    private async Task<(IReadOnlyList<UserSummary> Rows, HashSet<Guid> Connections, HashSet<Guid> Hidden)?> QueryAsync(
        SearchRequest request, int skip, int take, CancellationToken ct)
    {
        var context = await ContextAsync(request.ViewerId, ct);
        if (context is null)
        {
            return null;
        }

        var rows = await users.SearchPeopleAsync(Query(request.Text, context.Value, skip, take), ct);
        return (rows, context.Value.Connections, context.Value.Hidden);
    }

    private async Task<(Guid Viewer, Guid? GroupId, HashSet<Guid> Hidden, HashSet<Guid> Connections)?> ContextAsync(Guid viewerId, CancellationToken ct)
    {
        try
        {
            await people.CallerAsync(viewerId, ct); // compte vérifié et actif, sinon NetworkException
        }
        catch (NetworkException)
        {
            return null;
        }

        var me = await people.UserAsync(viewerId, ct);
        return (viewerId, me?.GroupId, await people.HiddenAsync(viewerId, ct), await people.ConnectionIdsAsync(viewerId, ct));
    }

    private static PeopleSearchQuery Query(string text, (Guid Viewer, Guid? GroupId, HashSet<Guid> Hidden, HashSet<Guid> Connections) c, int skip, int take) =>
        new(text, [.. c.Hidden, c.Viewer], c.Connections, c.GroupId, skip, take);
}

/// <summary>
/// Publications du réseau que le compte a le droit de voir : « Toute la FSM », ou « Mes connexions » d'une personne
/// connectée (et les siennes) ; jamais masquées, retirées ni d'un compte bloqué ou suspendu.
/// </summary>
internal sealed class NetworkPostSearchProvider(NetworkDbContext db, People people) : ISearchProvider
{
    public SearchType Type => SearchType.Publications;

    public async Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = await QueryAsync(request, cancellationToken);
        if (query is null)
        {
            return SearchResults.Empty;
        }

        var ts = SearchText.PrefixTsQuery(request.Text)!;
        var posts = await query
            .OrderByDescending(p => EF.Property<NpgsqlTsVector>(p, "SearchVector").Rank(EF.Functions.ToTsQuery("french", ts)))
            .ThenByDescending(p => p.CreatedAt)
            .Skip(request.Skip).Take(request.Take + 1)
            .Select(p => new { p.Id, p.AuthorId, p.Body, p.Visibility, p.CreatedAt })
            .ToListAsync(cancellationToken);
        var shown = posts.Take(request.Take).ToList();
        var authors = await people.UsersAsync(shown.Select(p => p.AuthorId).Distinct(), cancellationToken);
        var cards = await people.CardsAsync(request.ViewerId, authors.Keys, cancellationToken);
        var hits = shown.Where(p => authors.TryGetValue(p.AuthorId, out var a) && a.IsActive && cards.ContainsKey(p.AuthorId))
            .Select(p => new SearchHit(SearchType.Publications, p.Id.ToString(), cards[p.AuthorId].Name,
                p.Visibility == NetworkVisibility.Fsm ? "Publication · Toute la FSM" : "Publication · Mes connexions",
                $"/reseau/publications/{p.Id}", cards[p.AuthorId].AvatarUrl, null, SearchText.Excerpt(p.Body, request.Text), p.CreatedAt))
            .ToList();
        return new SearchResults(hits, posts.Count > request.Take);
    }

    public async Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default)
    {
        var query = await QueryAsync(request, cancellationToken);
        return query is null ? 0 : await query.Take(cap).CountAsync(cancellationToken);
    }

    private async Task<IQueryable<Domain.Post>?> QueryAsync(SearchRequest request, CancellationToken ct)
    {
        var ts = SearchText.PrefixTsQuery(request.Text);
        if (ts is null)
        {
            return null;
        }

        try
        {
            await people.CallerAsync(request.ViewerId, ct);
        }
        catch (NetworkException)
        {
            return null;
        }

        var hidden = (await people.HiddenAsync(request.ViewerId, ct)).ToList();
        var circle = (await people.ConnectionIdsAsync(request.ViewerId, ct)).Append(request.ViewerId).ToList();
        return db.Posts.AsNoTracking()
            .Where(p => p.Status == NetworkPostStatus.Visible && (p.Visibility == NetworkVisibility.Fsm || circle.Contains(p.AuthorId)))
            .Where(p => !hidden.Contains(p.AuthorId))
            .Where(p => EF.Property<NpgsqlTsVector>(p, "SearchVector").Matches(EF.Functions.ToTsQuery("french", ts)));
    }
}
