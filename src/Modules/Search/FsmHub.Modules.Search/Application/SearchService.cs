using System.ComponentModel.DataAnnotations;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Search.Application;

/// <param name="Q">Texte recherché (2 caractères au moins, 3 pour les personnes ; 100 au plus). Jamais journalisé.</param>
public sealed record SuggestRequest([property: MaxLength(200)] string? Q);

/// <param name="Q">Texte recherché.</param>
/// <param name="Type">Type de résultats ; absent : « Tout » (5 résultats par type).</param>
/// <param name="Page">Page (20 résultats ; personnes : 100 au plus, soit 5 pages).</param>
public sealed record SearchQueryRequest([property: MaxLength(200)] string? Q, SearchType? Type, int? Page);

/// <summary>Total : nombre de résultats plafonné à 100 (« 99+ »), seulement en première page de la recherche complète.</summary>
public sealed record SearchGroup(SearchType Type, IReadOnlyList<SearchHit> Items, bool HasMore, int? Total);

/// <summary>
/// Limited : compte non vérifié (seules les salles sont cherchées).<br/>
/// PeopleTooShort : personnes cherchées à partir de 3 caractères.<br/>
/// PeopleLimited : plafond horaire de recherches de personnes atteint (les autres types restent disponibles).<br/>
/// PeopleCapped : 100 personnes au plus par recherche : affiner la recherche.
/// </summary>
public sealed record SearchResponse(IReadOnlyList<SearchGroup> Groups, bool Limited, bool PeopleTooShort, bool PeopleLimited, bool PeopleCapped);

/// <summary>Compte qui a atteint le plafond horaire de recherches de personnes (sans les termes recherchés).</summary>
public sealed record PeopleLimitDto(Guid UserId, string Name, string Role, int Hours, DateTimeOffset LastAt);

/// <summary>Une heure où un compte a atteint le plafond de recherches de personnes.</summary>
public sealed class PeopleLimitHit
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset HourStart { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

internal interface ISearchDb
{
    DbSet<PeopleLimitHit> PeopleLimits { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Recherche globale : chaque module cherche dans ses données avec ses propres droits (pas d'index central).
/// Anti-aspiration des personnes : 3 caractères minimum, 100 résultats au plus par recherche, 300 recherches
/// renvoyant des personnes par heure et par compte ; au-delà, les personnes sont masquées (le reste reste disponible)
/// et le compte est signalé à l'administration. Les termes recherchés ne sont jamais journalisés.
/// </summary>
internal sealed partial class SearchService(
    IEnumerable<ISearchProvider> providers,
    IUserDirectory users,
    IHourlyQuota quota,
    ISearchDb db,
    TimeProvider clock,
    ILogger<SearchService> logger)
{
    public const int MinLength = 2;
    public const int PeopleMinLength = 3;
    public const int PageSize = 20;
    public const int PeopleMaxResults = 100;
    public const int PeopleRequestsPerHour = 300;
    public const int CountCap = 100;
    private const int SuggestPerType = 3;
    private const int OverviewPerType = 5;
    private const string PeopleBucket = "search-people";

    public Task<SearchResponse> SuggestAsync(Guid viewerId, string? q, CancellationToken ct) =>
        RunAsync(viewerId, q, null, 1, SuggestPerType, withTotals: false, ct);

    public Task<SearchResponse> SearchAsync(Guid viewerId, SearchQueryRequest request, CancellationToken ct) =>
        request.Type is null
            ? RunAsync(viewerId, request.Q, null, 1, OverviewPerType, withTotals: true, ct)
            : RunAsync(viewerId, request.Q, request.Type, Math.Max(1, request.Page ?? 1), PageSize, withTotals: (request.Page ?? 1) <= 1, ct);

    private async Task<SearchResponse> RunAsync(Guid viewerId, string? q, SearchType? only, int page, int size, bool withTotals, CancellationToken ct)
    {
        var text = SearchText.Normalize(q);
        if (text.Length < MinLength)
        {
            return new SearchResponse([], false, true, false, false);
        }

        var me = await users.FindAsync(viewerId, ct);
        var limited = me is null || !me.IsVerified;
        var peopleTooShort = text.Length < PeopleMinLength;
        var peopleLimited = false;
        var peopleCapped = false;
        var groups = new List<SearchGroup>();

        // Un seul fournisseur à la fois : plusieurs partagent le même DbContext (comptes) dans la requête.
        foreach (var provider in providers.OrderBy(p => p.Type))
        {
            var type = provider.Type;
            var showItems = only is null || only == type;
            if (!showItems && !withTotals)
            {
                continue;
            }

            if (type == SearchType.Personnes)
            {
                if (limited || peopleTooShort)
                {
                    continue;
                }

                if (await quota.CurrentAsync(PeopleBucket, viewerId) >= PeopleRequestsPerHour)
                {
                    peopleLimited = true;
                    await RecordLimitAsync(viewerId, ct);
                    continue;
                }
            }

            var skip = (page - 1) * size;
            var take = size;
            if (type == SearchType.Personnes)
            {
                take = Math.Min(size, PeopleMaxResults - skip);
            }

            SearchResults results = SearchResults.Empty;
            if (showItems && take > 0)
            {
                results = await provider.SearchAsync(new SearchRequest(viewerId, text, skip, take), ct);
            }

            if (type == SearchType.Personnes)
            {
                if (results.Items.Count > 0)
                {
                    await quota.TryAcquireAsync(PeopleBucket, viewerId, PeopleRequestsPerHour);
                }

                // 100 personnes au plus par recherche : pas de page au-delà.
                if (showItems && skip + take >= PeopleMaxResults && (results.HasMore || take <= 0))
                {
                    peopleCapped = true;
                    results = results with { HasMore = false };
                }
            }

            int? total = withTotals ? await provider.CountAsync(new SearchRequest(viewerId, text, 0, CountCap), CountCap, ct) : null;
            if (results.Items.Count > 0 || (total ?? 0) > 0)
            {
                groups.Add(new SearchGroup(type, showItems ? results.Items : [], showItems && results.HasMore, total));
            }
        }

        return new SearchResponse(groups, limited, peopleTooShort && !limited, peopleLimited, peopleCapped);
    }

    /// <summary>Une ligne par compte et par heure : visible dans l'administration (sans les termes recherchés).</summary>
    private async Task RecordLimitAsync(Guid userId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        if (await db.PeopleLimits.AnyAsync(h => h.UserId == userId && h.HourStart == hour, ct))
        {
            return;
        }

        db.PeopleLimits.Add(new PeopleLimitHit { Id = Guid.CreateVersion7(now), UserId = userId, HourStart = hour, CreatedAt = now });
        try
        {
            await db.SaveChangesAsync(ct);
            LogPeopleLimit(userId, PeopleRequestsPerHour);
        }
        catch (DbUpdateException)
        {
            // Deux requêtes simultanées : déjà enregistré pour cette heure.
        }
    }

    /// <summary>Comptes ayant atteint le plafond pendant les 30 derniers jours, du plus récent au plus ancien.</summary>
    public async Task<IReadOnlyList<PeopleLimitDto>> PeopleLimitsAsync(CancellationToken ct)
    {
        var since = clock.GetUtcNow().AddDays(-30);
        var rows = await db.PeopleLimits.AsNoTracking().Where(h => h.HourStart >= since)
            .GroupBy(h => h.UserId)
            .Select(g => new { UserId = g.Key, Hours = g.Count(), LastAt = g.Max(h => h.HourStart) })
            .ToListAsync(ct);
        var accounts = await users.FindManyAsync(rows.Select(r => r.UserId), ct);
        return rows.OrderByDescending(r => r.LastAt).Select(r =>
        {
            var u = accounts.GetValueOrDefault(r.UserId);
            return new PeopleLimitDto(r.UserId, u is null ? "Compte supprimé" : $"{u.FirstName} {u.LastName}", u?.Role ?? "Etudiant", r.Hours, r.LastAt);
        }).ToList();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Recherche de personnes plafonnée pour le compte {UserId} ({Limit} par heure) : personnes masquées jusqu'à l'heure suivante.")]
    private partial void LogPeopleLimit(Guid userId, int limit);
}
