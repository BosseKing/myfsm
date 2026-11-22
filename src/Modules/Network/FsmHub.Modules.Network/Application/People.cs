using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Network.Application;

/// <summary>Adresses des fichiers servis par /media (cookie média, cache navigateur d'un an : la version est dans l'adresse).</summary>
internal static class MediaPaths
{
    public const string StoragePrefix = "network/";

    public static string Avatar(Guid userId, long version, int size) => $"avatars/{userId}/{version}/{size}.webp";

    public static string Banner(Guid userId, long version, int width) => $"banners/{userId}/{version}/{width}.webp";

    public static string Image(Guid imageId, int size) => $"posts/{imageId}/{size}.webp";

    public static string Url(string path) => "/media/" + path;

    public static string Key(string path) => StoragePrefix + path;
}

/// <summary>
/// Personnes du réseau : appelant, blocages, connexions, profils (créés au premier besoin avec une adresse fixe)
/// et cartes affichées dans les listes. Tout est relu en base : un blocage ou un réglage s'applique aussitôt.
/// </summary>
internal sealed class People(INetworkDb db, IUserDirectory users, IGroupLookup groups, TimeProvider clock)
{
    public async Task<NetworkCaller> CallerAsync(Guid userId, CancellationToken ct)
    {
        var me = await users.FindAsync(userId, ct);
        if (me is null || !me.IsActive || !me.IsVerified)
        {
            throw new NetworkException(403, "not_verified", "Vérifie ton compte pour accéder au réseau.");
        }

        var group = me.GroupId is { } g ? await groups.FindAsync(g, ct) : null;
        return new NetworkCaller(me.Id, me.Role, me.FirstName, me.LastName, me.VerifiedAt, group?.Program, group?.Level);
    }

    /// <summary>Comptes que j'ai bloqués et comptes qui m'ont bloqué.</summary>
    public async Task<HashSet<Guid>> HiddenAsync(Guid viewerId, CancellationToken ct)
    {
        var rows = await db.Blocks.AsNoTracking()
            .Where(b => b.BlockerId == viewerId || b.BlockedId == viewerId)
            .Select(b => b.BlockerId == viewerId ? b.BlockedId : b.BlockerId)
            .ToListAsync(ct);
        return [.. rows];
    }

    public async Task<bool> IsBlockedEitherWayAsync(Guid a, Guid b, CancellationToken ct) =>
        await db.Blocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b) || (x.BlockerId == b && x.BlockedId == a), ct);

    public async Task<HashSet<Guid>> ConnectionIdsAsync(Guid userId, CancellationToken ct)
    {
        var rows = await db.Connections.AsNoTracking()
            .Where(c => c.UserA == userId || c.UserB == userId)
            .Select(c => c.UserA == userId ? c.UserB : c.UserA)
            .ToListAsync(ct);
        return [.. rows];
    }

    public Task<bool> ConnectedAsync(Guid a, Guid b, CancellationToken ct)
    {
        var (low, high) = NetworkRules.Pair(a, b);
        return db.Connections.AnyAsync(c => c.UserA == low && c.UserB == high, ct);
    }

    /// <summary>
    /// Profil visible par le lecteur, d'après son adresse. 404 (sans dire pourquoi) si le compte est suspendu,
    /// non vérifié, ou si l'un des deux a bloqué l'autre.
    /// </summary>
    public async Task<(Profile Profile, UserSummary User)> VisibleByHandleAsync(NetworkCaller viewer, string handle, CancellationToken ct)
    {
        var key = (handle ?? string.Empty).Trim().ToLowerInvariant();
        var profile = await db.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Handle == key, ct)
            ?? throw NotFound();
        var user = await users.FindAsync(profile.UserId, ct);
        if (user is null || !user.IsActive || !user.IsVerified
            || (profile.UserId != viewer.UserId && await IsBlockedEitherWayAsync(viewer.UserId, profile.UserId, ct)))
        {
            throw NotFound();
        }

        return (profile, user);
    }

    /// <summary>Compte joignable (demande, blocage) : actif et vérifié. 404 sinon.</summary>
    public async Task<UserSummary> TargetAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindAsync(userId, ct);
        return user is { IsActive: true, IsVerified: true } ? user : throw NotFound();
    }

    public static NetworkException NotFound() => new(404, "profile_not_found", "Profil introuvable.");

    /// <summary>Profils des comptes donnés, créés s'ils n'existent pas encore (adresse générée, fixe ensuite).</summary>
    public async Task<Dictionary<Guid, Profile>> ProfilesAsync(IReadOnlyDictionary<Guid, UserSummary> people, CancellationToken ct)
    {
        var ids = people.Keys.ToList();
        var found = await db.Profiles.AsNoTracking().Where(p => ids.Contains(p.UserId)).ToDictionaryAsync(p => p.UserId, ct);
        foreach (var (id, user) in people)
        {
            if (!found.ContainsKey(id))
            {
                found[id] = await CreateAsync(user, ct);
            }
        }

        return found;
    }

    public async Task<Profile> ProfileAsync(UserSummary user, CancellationToken ct) =>
        (await ProfilesAsync(new Dictionary<Guid, UserSummary> { [user.Id] = user }, ct))[user.Id];

    /// <summary>Adresse unique : « prenom-nom », puis « prenom-nom-2 », « -3 »… (réessaie si deux créations se croisent).</summary>
    private async Task<Profile> CreateAsync(UserSummary user, CancellationToken ct)
    {
        var baseHandle = NetworkRules.HandleBase(user.FirstName, user.LastName);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var taken = await db.Profiles.AsNoTracking()
                .Where(p => p.Handle == baseHandle || p.Handle.StartsWith(baseHandle + "-"))
                .Select(p => p.Handle).ToListAsync(ct);
            var handle = baseHandle;
            for (var n = 2; taken.Contains(handle); n++)
            {
                handle = $"{baseHandle}-{n}";
            }

            var now = clock.GetUtcNow();
            var profile = new Profile
            {
                UserId = user.Id,
                Handle = handle,
                RequestPolicy = RequestPolicy.TousLesComptes,
                ConnectionsVisibility = ConnectionsVisibility.TousLesComptes,
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Profiles.Add(profile);
            try
            {
                await db.SaveChangesAsync(ct);
                db.Entry(profile).State = EntityState.Detached;
                return profile;
            }
            catch (DbUpdateException)
            {
                db.Entry(profile).State = EntityState.Detached;
                var existing = await db.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == user.Id, ct);
                if (existing is not null)
                {
                    return existing;
                }
            }
        }

        throw new NetworkException(409, "handle_conflict", "Réessaie dans un instant.");
    }

    /// <summary>
    /// Cartes des personnes (listes, auteurs). Compte bloqué (dans un sens ou l'autre) : nom seul, sans lien ni photo.
    /// </summary>
    public async Task<Dictionary<Guid, PersonCard>> CardsAsync(Guid viewerId, IEnumerable<Guid> userIds, CancellationToken ct, HashSet<Guid>? hidden = null)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        hidden ??= await HiddenAsync(viewerId, ct);
        var people = await users.FindManyAsync(ids, ct);
        var linkable = people.Values.Where(u => u.IsActive && u.IsVerified && !hidden.Contains(u.Id)).ToDictionary(u => u.Id);
        var profiles = await ProfilesAsync(linkable, ct);
        var groupIds = people.Values.Select(u => u.GroupId).OfType<Guid>().Distinct().ToList();
        var classes = groupIds.Count == 0 ? new Dictionary<Guid, GroupInfo>() : await groups.FindManyAsync(groupIds, ct);

        var result = new Dictionary<Guid, PersonCard>(people.Count);
        foreach (var u in people.Values)
        {
            profiles.TryGetValue(u.Id, out var p);
            var group = u.GroupId is { } g && classes.TryGetValue(g, out var info) ? info : null;
            result[u.Id] = new PersonCard(u.Id, $"{u.FirstName} {u.LastName}".Trim(), u.Role, p?.Handle,
                p?.AvatarVersion is { } v ? MediaPaths.Url(MediaPaths.Avatar(u.Id, v, NetworkLimits.AvatarSmall)) : null,
                u.Role is "Etudiant" or "Delegue" ? NetworkRules.ClassLabel(group?.Program, group?.Level) : null);
        }

        return result;
    }

    public static NetworkAuthor Author(PersonCard p) => new(p.UserId, p.Name, p.Role, p.Handle, p.AvatarUrl, p.ClassLabel);

    public static PersonCard Unknown(Guid id) => new(id, "Compte supprimé", "Etudiant", null, null, null);

    public Task<IReadOnlyDictionary<Guid, UserSummary>> UsersAsync(IEnumerable<Guid> ids, CancellationToken ct) => users.FindManyAsync(ids, ct);

    public Task<UserSummary?> UserAsync(Guid id, CancellationToken ct) => users.FindAsync(id, ct);

    public Task<IReadOnlyList<GroupInfo>> SelectableGroupsAsync(CancellationToken ct) => groups.ListSelectableAsync(ct);

    public Task<IReadOnlyList<UserSummary>> InGroupsAsync(IReadOnlyCollection<Guid> groupIds, int take, CancellationToken ct) => users.ListInGroupsAsync(groupIds, take, ct);
}
