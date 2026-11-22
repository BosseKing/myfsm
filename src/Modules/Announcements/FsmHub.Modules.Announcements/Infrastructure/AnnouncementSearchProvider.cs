using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;
using NpgsqlTypes;

namespace FsmHub.Modules.Announcements.Infrastructure;

/// <summary>
/// Annonces qui me concernent (mêmes règles que le fil : cibles qui contiennent ma classe), comptes vérifiés
/// seulement. Plein texte sur le titre et le texte. Les annonces expirées sont incluses, marquées et classées après.
/// </summary>
internal sealed class AnnouncementSearchProvider(AnnouncementService announcements, IUserDirectory users, TimeProvider clock) : ISearchProvider
{
    public SearchType Type => SearchType.Annonces;

    private static readonly Dictionary<AnnouncementCategory, string> Categories = new()
    {
        [AnnouncementCategory.Information] = "Information", [AnnouncementCategory.Examen] = "Examen",
        [AnnouncementCategory.ChangementEmploiDuTemps] = "Changement d'emploi du temps", [AnnouncementCategory.Absence] = "Absence",
        [AnnouncementCategory.Evenement] = "Événement",
    };

    public async Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        var query = await QueryAsync(request, cancellationToken);
        if (query is null)
        {
            return SearchResults.Empty;
        }

        var now = clock.GetUtcNow();
        var ts = SearchText.PrefixTsQuery(request.Text)!;
        var rows = await query
            .OrderBy(a => a.ExpiresAt != null && a.ExpiresAt <= now)
            .ThenByDescending(a => EF.Property<NpgsqlTsVector>(a, "SearchVector").Rank(EF.Functions.ToTsQuery("french", ts)))
            .ThenByDescending(a => a.CreatedAt)
            .Skip(request.Skip).Take(request.Take + 1)
            .Select(a => new { a.Id, a.Title, a.Body, a.Category, a.AuthorFirstName, a.AuthorLastName, a.AuthorRole, a.ExpiresAt, a.CreatedAt })
            .ToListAsync(cancellationToken);
        var hits = rows.Take(request.Take).Select(a => new SearchHit(SearchType.Annonces, a.Id.ToString(), a.Title,
            $"{Categories[a.Category]} · {AuthorNames.Display(a.AuthorFirstName, a.AuthorLastName, a.AuthorRole.ToString())}",
            $"/annonces/{a.Id}", null, a.ExpiresAt is { } e && e <= now ? "Expirée" : null,
            SearchText.Excerpt(a.Body, request.Text), a.CreatedAt)).ToList();
        return new SearchResults(hits, rows.Count > request.Take);
    }

    public async Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default)
    {
        var query = await QueryAsync(request, cancellationToken);
        return query is null ? 0 : await query.Take(cap).CountAsync(cancellationToken);
    }

    private async Task<IQueryable<Announcement>?> QueryAsync(SearchRequest request, CancellationToken ct)
    {
        var ts = SearchText.PrefixTsQuery(request.Text);
        var me = await users.FindAsync(request.ViewerId, ct);
        if (ts is null || me is not { IsActive: true, IsVerified: true })
        {
            return null;
        }

        var caller = await announcements.CallerAsync(me.Id, me.Role, me.GroupId, ct);
        return announcements.VisibleTo(caller).AsNoTracking()
            .Where(a => EF.Property<NpgsqlTsVector>(a, "SearchVector").Matches(EF.Functions.ToTsQuery("french", ts)));
    }
}
