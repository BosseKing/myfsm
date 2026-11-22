using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.SharedKernel.Search;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Timetable.Infrastructure;

/// <summary>
/// Salles (catalogue, sans les salles masquées) : seulement si le flag des salles libres est actif, pour tous les comptes
/// connectés, vérifiés ou non (comme la page Salles). Nom, clé et bâtiment, sans accents ni casse.
/// </summary>
internal sealed class RoomSearchProvider(RoomService rooms, IOptionsMonitor<RoomOccupancyOptions> flag) : ISearchProvider
{
    public SearchType Type => SearchType.Salles;

    public async Task<SearchResults> SearchAsync(SearchRequest request, CancellationToken cancellationToken = default)
    {
        var found = await MatchesAsync(request.Text, cancellationToken);
        var hits = found.Skip(request.Skip).Take(request.Take).Select(r => new SearchHit(SearchType.Salles, r.Key, r.Name,
            string.Join(" · ", new[] { r.Building, TypeLabel(r.Type), r.Capacity is { } c ? $"{c} places" : null }.Where(x => x is not null)),
            $"/salles/{r.Key}", null, null, null, null)).ToList();
        return new SearchResults(hits, found.Count > request.Skip + request.Take);
    }

    public async Task<int> CountAsync(SearchRequest request, int cap, CancellationToken cancellationToken = default) =>
        Math.Min(cap, (await MatchesAsync(request.Text, cancellationToken)).Count);

    private async Task<List<RoomDto>> MatchesAsync(string text, CancellationToken ct)
    {
        var needle = SearchText.Normalize(text);
        if (!flag.CurrentValue.Enabled || needle.Length == 0)
        {
            return [];
        }

        var compact = RoomNames.Key(needle);
        var catalog = (await rooms.FiltersAsync(ct)).Rooms;
        return catalog
            .Select(r => (Room: r, Name: SearchText.Normalize(r.Name), Building: SearchText.Normalize(r.Building)))
            .Where(x => x.Name.Contains(needle, StringComparison.Ordinal) || x.Room.Key.Contains(compact, StringComparison.Ordinal)
                || x.Building.Contains(needle, StringComparison.Ordinal))
            .OrderBy(x => x.Name.StartsWith(needle, StringComparison.Ordinal) || x.Room.Key.StartsWith(compact, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(x => x.Room.Name, StringComparer.Create(new System.Globalization.CultureInfo("fr-FR"), true))
            .Select(x => x.Room)
            .ToList();
    }

    private static string TypeLabel(RoomType type) => type switch
    {
        RoomType.Amphi => "Amphi",
        RoomType.Labo => "Labo",
        _ => "Salle",
    };
}
