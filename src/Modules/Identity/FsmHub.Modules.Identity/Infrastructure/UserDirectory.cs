using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Infrastructure;

/// <summary>
/// Annuaire des comptes pour les autres modules. Service limité à la requête HTTP : un compte déjà lu dans la même
/// requête n'est pas relu (chaque module résout l'appelant ; sans ce cache, jusqu'à 9 lectures identiques). Rien
/// n'est gardé d'une requête à l'autre.
/// </summary>
internal sealed class UserDirectory(IdentityDbContext db, FsmHub.Modules.Groups.Contracts.IGroupLookup groups) : IUserDirectory
{
    private readonly Dictionary<Guid, UserSummary?> _seen = [];

    public async Task<UserSummary?> FindAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (_seen.TryGetValue(userId, out var known))
        {
            return known;
        }

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId, u.Status == UserStatus.Active, u.VerifiedAt, u.HideFromSearch))
            .FirstOrDefaultAsync(cancellationToken);
        _seen[userId] = user;
        return user;
    }

    public async Task<IReadOnlyDictionary<Guid, UserSummary>> FindManyAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var ids = userIds.Distinct().ToList();
        var missing = ids.Where(id => !_seen.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            var found = await db.Users.AsNoTracking()
                .Where(u => missing.Contains(u.Id))
                .Select(u => new UserSummary(u.Id, u.FirstName, u.LastName, u.Role.ToString(), u.VerifiedAt != null, u.GroupId, u.Status == UserStatus.Active, u.VerifiedAt, u.HideFromSearch))
                .ToDictionaryAsync(u => u.Id, cancellationToken);
            foreach (var id in missing)
            {
                _seen[id] = found.GetValueOrDefault(id);
            }
        }

        return ids.Where(id => _seen[id] is not null).ToDictionary(id => id, id => _seen[id]!);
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

    public async Task<IReadOnlyList<Guid>> PageMemberIdsAsync(IReadOnlyCollection<Guid>? groupIds, bool includeTeachers, Guid? after, int take, CancellationToken cancellationToken = default)
    {
        // Ordre et curseur dans PostgreSQL (l'ordre des uuid n'est pas celui de Guid.CompareTo en .NET).
        var cursor = after ?? Guid.Empty;
        var hasCursor = after is not null;
        var classes = groupIds?.ToArray() ?? [];
        var allClasses = groupIds is null;
        return await db.Database.SqlQuery<Guid>($"""
            SELECT u.id AS "Value" FROM identity.users u
            WHERE u.status = 'Active' AND u.verified_at IS NOT NULL
              AND (({allClasses} AND (u.role IN ('Etudiant', 'Delegue') OR ({includeTeachers} AND u.role = 'Enseignant')))
                   OR (NOT {allClasses} AND u.role IN ('Etudiant', 'Delegue') AND u.group_id = ANY({classes})))
              AND (NOT {hasCursor} OR u.id > {cursor})
            ORDER BY u.id
            LIMIT {take}
            """).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ModeratorIdsAsync(string? program, int? level, CancellationToken cancellationToken = default)
    {
        var admins = await db.Users.AsNoTracking().Where(u => u.Status == UserStatus.Active && u.Role == UserRole.Admin).Select(u => u.Id).ToListAsync(cancellationToken);
        if (program is null || level is null)
        {
            return admins;
        }

        var classIds = (await groups.ListSelectableAsync(cancellationToken)).Where(g => g.Program == program && g.Level == level).Select(g => g.Id).ToList();
        var delegates = await db.Users.AsNoTracking()
            .Where(u => u.Status == UserStatus.Active && u.Role == UserRole.Delegue && u.VerifiedAt != null && u.GroupId != null && classIds.Contains(u.GroupId.Value))
            .Select(u => u.Id).ToListAsync(cancellationToken);
        return [.. admins, .. delegates];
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
