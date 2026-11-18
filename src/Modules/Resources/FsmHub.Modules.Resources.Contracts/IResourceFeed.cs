namespace FsmHub.Modules.Resources.Contracts;

/// <summary>
/// Nouvelles ressources d'une matière publiées le même jour (heure de Tunis), affichées en une seule ligne
/// du fil : « 5 nouvelles ressources en Algèbre 1 ».
/// </summary>
/// <param name="Program">Filière.</param>
/// <param name="Level">Niveau.</param>
/// <param name="SubjectKey">Clé de la matière (lien vers sa page).</param>
/// <param name="SubjectName">Nom de la matière.</param>
/// <param name="Day">Jour de publication (heure de Tunis).</param>
/// <param name="Count">Nombre de ressources du groupe.</param>
/// <param name="LatestAt">Publication la plus récente du groupe (tri et pagination du fil).</param>
/// <param name="NewCount">Ressources publiées après <c>since</c> par d'autres que le lecteur.</param>
/// <param name="LatestTitles">Titres des 3 plus récentes.</param>
public sealed record ResourceFeedGroup(
    string Program,
    int Level,
    string SubjectKey,
    string SubjectName,
    DateOnly Day,
    int Count,
    int NewCount,
    DateTimeOffset LatestAt,
    IReadOnlyList<string> LatestTitles);

/// <summary>Ressources visibles d'une filière et d'un niveau, regroupées pour le fil d'actualité.</summary>
public interface IResourceFeed
{
    /// <summary>Groupes dont la ressource la plus récente est antérieure à <paramref name="before"/> (pagination), du plus récent au plus ancien.</summary>
    Task<IReadOnlyList<ResourceFeedGroup>> GetGroupsAsync(
        string program, int level, Guid viewerId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default);

    /// <summary>Ressources publiées après <paramref name="since"/> par d'autres que le lecteur.</summary>
    Task<int> CountNewAsync(string program, int level, Guid viewerId, DateTimeOffset since, CancellationToken cancellationToken = default);
}
