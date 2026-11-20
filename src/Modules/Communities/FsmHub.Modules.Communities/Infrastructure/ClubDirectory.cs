using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Communities.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Communities.Infrastructure;

/// <summary>Clubs confirmés d'un compte (profil public) et membres des mêmes clubs (suggestions). Jamais les groupes.</summary>
internal sealed class ClubDirectory(ICommunitiesDb db, CommunityService communities) : IClubDirectory
{
    public async Task<IReadOnlyList<MemberClub>> ConfirmedClubsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var rows = await db.People.AsNoTracking()
            .Where(p => p.UserId == userId && p.Membership == Membership.Confirme)
            .Join(ActiveClubs(), p => p.CommunityId, c => c.Id, (p, c) => new { c.Id, c.Name, c.Slug, c.ImageId, p.Position })
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);
        var result = new List<MemberClub>(rows.Count);
        foreach (var r in rows)
        {
            result.Add(new MemberClub(r.Id, r.Name, r.Slug, await communities.ImageUrlAsync(r.ImageId, cancellationToken), r.Position));
        }

        return result;
    }

    public async Task<IReadOnlyList<ClubFellow>> FellowMembersAsync(Guid userId, int take, CancellationToken cancellationToken = default)
    {
        var clubs = await db.People.AsNoTracking()
            .Where(p => p.UserId == userId && p.Membership == Membership.Confirme)
            .Join(ActiveClubs(), p => p.CommunityId, c => c.Id, (p, c) => new { c.Id, c.Name })
            .ToListAsync(cancellationToken);
        if (clubs.Count == 0)
        {
            return [];
        }

        var ids = clubs.Select(c => c.Id).ToList();
        var names = clubs.ToDictionary(c => c.Id, c => c.Name);
        var fellows = await db.People.AsNoTracking()
            .Where(p => ids.Contains(p.CommunityId) && p.Membership == Membership.Confirme && p.UserId != userId)
            .OrderByDescending(p => p.UpdatedAt)
            .Select(p => new { p.UserId, p.CommunityId })
            .Take(take)
            .ToListAsync(cancellationToken);
        return fellows.Select(f => new ClubFellow(f.UserId, names[f.CommunityId])).ToList();
    }

    private IQueryable<Community> ActiveClubs() =>
        db.Communities.AsNoTracking().Where(c => c.Kind == CommunityKind.Club && c.Status == CommunityStatus.Actif);
}
