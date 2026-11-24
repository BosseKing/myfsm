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

/// <summary>Ressource partagée sous son nom (jamais les dépôts anonymes), pour le profil public.</summary>
public sealed record SharedResource(Guid Id, string Title, string Type, string SubjectName, string Program, int Level, DateTimeOffset CreatedAt);

public sealed record SharedResourcePage(IReadOnlyList<SharedResource> Items, int Total);

/// <summary>Ressources visibles d'une filière et d'un niveau, regroupées pour le fil d'actualité.</summary>
public interface IResourceFeed
{
    /// <summary>Groupes dont la ressource la plus récente est antérieure à <paramref name="before"/> (pagination), du plus récent au plus ancien.</summary>
    Task<IReadOnlyList<ResourceFeedGroup>> GetGroupsAsync(
        string program, int level, Guid viewerId, DateTimeOffset since, DateTimeOffset? before, int take, CancellationToken cancellationToken = default);

    /// <summary>Ressources publiées après <paramref name="since"/> par d'autres que le lecteur.</summary>
    Task<int> CountNewAsync(string program, int level, Guid viewerId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Ressources visibles déposées par ce compte sous son nom (les dépôts anonymes ne sont jamais comptés).</summary>
    Task<SharedResourcePage> SharedByAsync(Guid uploaderId, int take, CancellationToken cancellationToken = default);
}

/// <summary>Ressource jointe à une annonce ou à une publication : un lien vers la ressource, jamais une copie du fichier.</summary>
public sealed record ResourceLink(Guid Id, string Title, string Type, string SubjectName, string Program, int Level);

public static class ResourceLinkRules
{
    /// <summary>Ressources jointes au plus par annonce ou publication.</summary>
    public const int Max = 3;
}

/// <summary>
/// Ressources jointes : seules les ressources en ligne sont renvoyées (une ressource retirée ou supprimée ensuite
/// disparaît simplement du lien). Toute ressource en ligne est lisible par les comptes vérifiés.
/// </summary>
public interface IResourceLinks
{
    Task<IReadOnlyDictionary<Guid, ResourceLink>> VisibleAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    /// <summary>Liste à enregistrer (sans doublons, dans l'ordre), ou null : plus de ResourceLinkRules.Max ressources, ou une ressource absente ou hors ligne.</summary>
    Task<List<Guid>?> CheckAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken = default);
}
