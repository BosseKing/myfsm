using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Infrastructure;

internal sealed class UserDirectory(IdentityDbContext db) : IUserDirectory
{
    public Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId, u.Status == UserStatus.Active, u.VerifiedAt, u.HideFromSearch))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        return await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId, u.Status == UserStatus.Active, u.VerifiedAt, u.HideFromSearch))
            .ToDictionaryAsync(u => u.Id, cancellationToken);
    }

    /// <summary>Invitations dans un groupe : même moteur que la recherche globale.</summary>
    public Task<IReadOnlyList<UserSummary>> SearchAsync(string text, int take, CancellationToken cancellationToken = default) =>
        SearchPeopleAsync(new PeopleSearchQuery(text, [], [], null, 0, take), cancellationToken);

    /// <summary>
    /// Nom complet sans accents ni casse (identity.f_unaccent, index GIN trigrammes) : correspondance partielle
    /// (« bouaz ») ou proche (« bouazis », « yasmin verifie ») grâce à pg_trgm, classée par ressemblance ;
    /// connexions puis classe remontées en tête.
    /// </summary>
    public async Task<IReadOnlyList<UserSummary>> SearchPeopleAsync(PeopleSearchQuery query, CancellationToken cancellationToken = default)
    {
        var text = SearchText.Normalize(query.Text);
        if (text.Length == 0 || query.Take <= 0)
        {
            return [];
        }

        var like = SearchText.ContainsPattern(text);
        var excluded = query.Excluded.ToArray();
        var preferred = query.Preferred.ToArray();
        var group = query.PreferredGroupId;
        var rows = await db.Database.SqlQuery<PersonRow>($"""
            SELECT u.id, u.first_name, u.last_name, u.role, u.group_id, u.verified_at
            FROM identity.users u
            WHERE u.status = 'Active' AND u.verified_at IS NOT NULL AND NOT u.hide_from_search AND u.role <> 'Admin'
              AND NOT (u.id = ANY({excluded}))
              AND ({text} <% identity.f_unaccent(lower(u.first_name || ' ' || u.last_name))
                   OR identity.f_unaccent(lower(u.first_name || ' ' || u.last_name)) LIKE {like})
            ORDER BY word_similarity({text}, identity.f_unaccent(lower(u.first_name || ' ' || u.last_name)))
                     + CASE WHEN u.id = ANY({preferred}) THEN 0.3 ELSE 0 END
                     + CASE WHEN u.group_id = CAST({group} AS uuid) THEN 0.1 ELSE 0 END DESC,
                     u.last_name, u.first_name, u.id
            OFFSET {query.Skip} LIMIT {query.Take}
            """).ToListAsync(cancellationToken);
        return rows.Select(r => new UserSummary(r.Id, r.FirstName, r.LastName, r.Role, true, r.GroupId, true, r.VerifiedAt, false)).ToList();
    }

    public async Task<int> CountPeopleAsync(PeopleSearchQuery query, int cap, CancellationToken cancellationToken = default)
    {
        var text = SearchText.Normalize(query.Text);
        if (text.Length == 0)
        {
            return 0;
        }

        var like = SearchText.ContainsPattern(text);
        var excluded = query.Excluded.ToArray();
        return await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM (
              SELECT 1 FROM identity.users u
              WHERE u.status = 'Active' AND u.verified_at IS NOT NULL AND NOT u.hide_from_search AND u.role <> 'Admin'
                AND NOT (u.id = ANY({excluded}))
                AND ({text} <% identity.f_unaccent(lower(u.first_name || ' ' || u.last_name))
                     OR identity.f_unaccent(lower(u.first_name || ' ' || u.last_name)) LIKE {like})
              LIMIT {cap}) AS found
            """).SingleAsync(cancellationToken);
    }

    private sealed record PersonRow(Guid Id, string FirstName, string LastName, string Role, Guid? GroupId, DateTimeOffset? VerifiedAt);

    public async Task<IReadOnlyList<UserSummary>> ListInGroupsAsync(IReadOnlyCollection<Guid> groupIds, int take, CancellationToken cancellationToken = default)
    {
        if (groupIds.Count == 0)
        {
            return [];
        }

        var ids = groupIds.ToList();
        return await db.Users.AsNoTracking()
            .Where(u => u.Status == UserStatus.Active && u.VerifiedAt != null && !u.HideFromSearch && u.GroupId != null && ids.Contains(u.GroupId.Value))
            .OrderByDescending(u => u.LastLoginAt).Take(take)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), true, u.GroupId, true, u.VerifiedAt, false))
            .ToListAsync(cancellationToken);
    }
}
