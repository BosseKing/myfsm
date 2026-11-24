using FsmHub.Modules.Resources.Contracts;
using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Resources.Infrastructure;

/// <summary>Ressources jointes aux annonces et publications : une requête pour toute la liste, ressources en ligne seulement.</summary>
internal sealed class ResourceLinks(ResourcesDbContext db) : IResourceLinks
{
    public async Task<IReadOnlyDictionary<Guid, ResourceLink>> VisibleAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, ResourceLink>();
        }

        var list = ids.Distinct().ToList();
        return await db.Resources.AsNoTracking().Where(r => list.Contains(r.Id) && r.Status == ResourceStatus.Visible)
            .ToDictionaryAsync(r => r.Id, r => new ResourceLink(r.Id, r.Title, r.Type.ToString(), r.SubjectName, r.Program, r.Level), cancellationToken);
    }

    public async Task<List<Guid>?> CheckAsync(IReadOnlyList<Guid>? ids, CancellationToken cancellationToken = default)
    {
        var list = (ids ?? []).Distinct().ToList();
        if (list.Count > ResourceLinkRules.Max)
        {
            return null;
        }

        return (await VisibleAsync(list, cancellationToken)).Count == list.Count ? list : null;
    }
}
