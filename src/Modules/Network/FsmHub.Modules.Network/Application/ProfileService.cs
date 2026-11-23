using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using FsmHub.Modules.Resources.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Network.Application;

/// <summary>
/// Profil public (/membres/{adresse}) : réservé aux comptes vérifiés ; 404 si le compte est suspendu ou si l'un des
/// deux a bloqué l'autre. Les groupes n'y figurent jamais ; les ressources anonymes non plus.
/// </summary>
internal sealed class ProfileService(
    INetworkDb db,
    People people,
    RelationService relations,
    IClubDirectory clubs,
    IResourceFeed resources,
    IDocumentProcessor processor,
    IFileStorage storage,
    IHourlyQuota quota,
    TimeProvider clock,
    ILogger<ProfileService> logger)
{
    public async Task<ProfileView> GetAsync(NetworkCaller caller, string handle, CancellationToken ct)
    {
        var (profile, user) = await people.VisibleByHandleAsync(caller, handle, ct);
        return await ViewAsync(caller, profile, user, ct);
    }

    public async Task<ProfileView> MineAsync(NetworkCaller caller, CancellationToken ct)
    {
        var user = await people.UserAsync(caller.UserId, ct) ?? throw People.NotFound();
        return await ViewAsync(caller, await people.ProfileAsync(user, ct), user, ct);
    }

    private async Task<ProfileView> ViewAsync(NetworkCaller caller, Profile profile, UserSummary user, CancellationToken ct)
    {
        var self = user.Id == caller.UserId;
        var now = clock.GetUtcNow();
        var connected = !self && await people.ConnectedAsync(caller.UserId, user.Id, ct);

        var relation = self ? Relation.Moi : connected ? Relation.Connecte : Relation.Aucune;
        Guid? requestId = null;
        if (relation == Relation.Aucune)
        {
            var (low, high) = NetworkRules.Pair(caller.UserId, user.Id);
            var open = await db.Requests.AsNoTracking()
                .Where(r => r.PairLow == low && r.PairHigh == high && (r.Status == RequestStatus.EnAttente || r.Status == RequestStatus.Ignoree)
                    && r.CreatedAt > now - NetworkLimits.RequestLifetime)
                .FirstOrDefaultAsync(ct);
            if (open is not null)
            {
                relation = open.SenderId == caller.UserId ? Relation.DemandeEnvoyee : Relation.DemandeRecue;
                requestId = open.Id;
            }
        }

        var canRequest = false;
        string? cannot = null;
        DateTimeOffset? cooldown = null;
        if (relation == Relation.Aucune)
        {
            var blocker = await relations.RequestBlockerAsync(caller, user.Id, now, ct);
            canRequest = blocker is null;
            cooldown = (blocker as CooldownException)?.Until;
            cannot = blocker switch
            {
                null => null,
                CooldownException => "cooldown",
                { Code: "request_not_allowed" } => "policy",
                _ => "limit",
            };
        }

        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var theirs = await people.ConnectionIdsAsync(user.Id, ct);
        theirs.ExceptWith(hidden);
        // Comptes suspendus : connexions conservées pour la réactivation, mais ni comptées ni affichées.
        var accounts = await people.UsersAsync(theirs, ct);
        theirs.RemoveWhere(id => !accounts.TryGetValue(id, out var a) || !a.IsActive);
        var canSee = NetworkRules.CanSeeConnections(profile.ConnectionsVisibility, self, connected, caller.IsAdmin);
        var mutualIds = new List<Guid>();
        if (!self)
        {
            var mine = await people.ConnectionIdsAsync(caller.UserId, ct);
            mutualIds = theirs.Where(mine.Contains).ToList();
        }

        // « Moi seul » : le nombre de connexions en commun reste affiché, mais ni noms ni photos.
        var showMutualPeople = !self && profile.ConnectionsVisibility != ConnectionsVisibility.MoiSeul;
        var mutualCards = showMutualPeople && mutualIds.Count > 0
            ? (await people.CardsAsync(caller.UserId, mutualIds.Take(3), ct, hidden)).Values.ToList()
            : [];

        var clubList = await clubs.ConfirmedClubsAsync(user.Id, ct);
        var resourceCount = (await resources.SharedByAsync(user.Id, 0, ct)).Total;
        var postCount = await db.Posts.AsNoTracking().CountAsync(p => p.AuthorId == user.Id && (
            self ? p.Status != NetworkPostStatus.Supprimee && p.Status != NetworkPostStatus.Retiree
                 : p.Status == NetworkPostStatus.Visible && (p.Visibility == NetworkVisibility.Fsm || connected)), ct);
        var reported = !self && await db.Reports.AsNoTracking().AnyAsync(r => r.Active && r.ReporterId == caller.UserId
            && r.TargetUserId == user.Id && r.TargetType == NetworkReportTarget.Profil, ct);

        var groupInfo = await people.CardsAsync(caller.UserId, [user.Id], ct, []);
        var classLabel = groupInfo.TryGetValue(user.Id, out var card) ? card.ClassLabel : null;
        var ban = profile.PostingSuspendedUntil is { } until && until > now ? new PostingBanDto(until, profile.PostingSuspensionReason) : null;

        return new ProfileView(
            user.Id, profile.Handle, user.FirstName, user.LastName, user.Role, classLabel,
            profile.Bio, profile.Tags, profile.LinkedIn, profile.GitHub, profile.Website,
            profile.AvatarVersion is { } av ? MediaPaths.Url(MediaPaths.Avatar(user.Id, av, NetworkLimits.AvatarLarge)) : null,
            profile.AvatarVersion is { } av2 ? MediaPaths.Url(MediaPaths.Avatar(user.Id, av2, NetworkLimits.AvatarSmall)) : null,
            profile.BannerVersion is { } bv ? MediaPaths.Url(MediaPaths.Banner(user.Id, bv, NetworkLimits.BannerLarge)) : null,
            profile.BannerVersion is { } bv2 ? MediaPaths.Url(MediaPaths.Banner(user.Id, bv2, NetworkLimits.BannerSmall)) : null,
            relation, requestId, canRequest, cannot, cooldown,
            canSee, canSee ? theirs.Count : null,
            mutualIds.Count, mutualCards,
            clubList, resourceCount, postCount, reported,
            self ? new ProfilePrivacy(profile.RequestPolicy, profile.ConnectionsVisibility) : null,
            self || caller.IsAdmin ? ban : null);
    }

    // ======================= Mon profil =======================

    public async Task<ProfileView> UpdateAsync(NetworkCaller caller, ProfileRequest request, CancellationToken ct)
    {
        var bio = string.IsNullOrWhiteSpace(request.Bio) ? null : request.Bio.Trim();
        if (bio?.Length > NetworkLimits.BioMax)
        {
            throw new NetworkException(400, "bio_too_long", $"La bio fait {NetworkLimits.BioMax} caractères au plus.");
        }

        var tags = NetworkRules.NormalizeTags(request.Tags, out var tagError) ?? throw new NetworkException(400, "invalid_tags", tagError!);
        if (!NetworkRules.TryNormalizeLink(request.LinkedIn, LinkKind.LinkedIn, out var linkedIn))
        {
            throw new NetworkException(400, "invalid_linkedin", "Lien LinkedIn invalide : une adresse https://www.linkedin.com/… est attendue.");
        }

        if (!NetworkRules.TryNormalizeLink(request.GitHub, LinkKind.GitHub, out var gitHub))
        {
            throw new NetworkException(400, "invalid_github", "Lien GitHub invalide : une adresse https://github.com/… est attendue.");
        }

        if (!NetworkRules.TryNormalizeLink(request.Website, LinkKind.Website, out var website))
        {
            throw new NetworkException(400, "invalid_website", "Lien du portfolio invalide : seules les adresses https:// sont acceptées.");
        }

        var profile = await TrackedAsync(caller, ct);
        profile.Bio = bio;
        profile.Tags = [.. tags];
        profile.LinkedIn = linkedIn;
        profile.GitHub = gitHub;
        profile.Website = website;
        profile.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await MineAsync(caller, ct);
    }

    /// <summary>Réglage appliqué dès la requête suivante (relu en base, sans cache).</summary>
    public async Task<ProfileView> SetPrivacyAsync(NetworkCaller caller, PrivacyRequest request, CancellationToken ct)
    {
        var profile = await TrackedAsync(caller, ct);
        profile.RequestPolicy = request.RequestPolicy;
        profile.ConnectionsVisibility = request.ConnectionsVisibility;
        profile.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await MineAsync(caller, ct);
    }

    /// <summary>Photo (recadrée en carré dans le navigateur) : WebP 96 et 400 px, sans EXIF ; l'ancienne est supprimée.</summary>
    public async Task<ProfileView> SetAvatarAsync(NetworkCaller caller, byte[] content, CancellationToken ct) =>
        await SetPictureAsync(caller, content, banner: false, ct);

    /// <summary>Bannière (recadrée au format 3:1 dans le navigateur) : WebP 600×200 et 1 500×500.</summary>
    public async Task<ProfileView> SetBannerAsync(NetworkCaller caller, byte[] content, CancellationToken ct) =>
        await SetPictureAsync(caller, content, banner: true, ct);

    public async Task<ProfileView> RemovePictureAsync(NetworkCaller caller, bool banner, CancellationToken ct)
    {
        var profile = await TrackedAsync(caller, ct);
        await DeletePictureAsync(profile, banner, ct);
        profile.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await MineAsync(caller, ct);
    }

    private async Task<ProfileView> SetPictureAsync(NetworkCaller caller, byte[] content, bool banner, CancellationToken ct)
    {
        if (!await quota.TryAcquireAsync("network-pictures", caller.UserId, 20))
        {
            throw new NetworkException(429, "upload_rate_limited", "Trop d'envois en une heure : réessaie plus tard.");
        }

        var data = ImageInput.Check(content);
        var now = clock.GetUtcNow();
        var version = now.ToUnixTimeMilliseconds();
        var sizes = banner
            ? new[] { (NetworkLimits.BannerSmall, NetworkLimits.BannerSmall / 3), (NetworkLimits.BannerLarge, NetworkLimits.BannerLarge / 3) }
            : [(NetworkLimits.AvatarSmall, NetworkLimits.AvatarSmall), (NetworkLimits.AvatarLarge, NetworkLimits.AvatarLarge)];
        long bytes = 0;
        foreach (var (w, h) in sizes)
        {
            var image = processor.ToWebp(data, w, h);
            bytes += image.Content.LongLength;
            var path = banner ? MediaPaths.Banner(caller.UserId, version, w) : MediaPaths.Avatar(caller.UserId, version, w);
            await storage.UploadAsync(MediaPaths.Key(path), new MemoryStream(image.Content), "image/webp", ct);
        }

        var profile = await TrackedAsync(caller, ct);
        await DeletePictureAsync(profile, banner, ct);
        if (banner)
        {
            profile.BannerVersion = version;
            profile.BannerBytes = bytes;
        }
        else
        {
            profile.AvatarVersion = version;
            profile.AvatarBytes = bytes;
        }

        profile.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return await MineAsync(caller, ct);
    }

    /// <summary>Supprime les fichiers de la photo ou de la bannière actuelle (utilisé aussi par la modération).</summary>
    internal async Task DeletePictureAsync(Profile profile, bool banner, CancellationToken ct)
    {
        var version = banner ? profile.BannerVersion : profile.AvatarVersion;
        if (version is not { } v)
        {
            return;
        }

        var paths = banner
            ? new[] { MediaPaths.Banner(profile.UserId, v, NetworkLimits.BannerSmall), MediaPaths.Banner(profile.UserId, v, NetworkLimits.BannerLarge) }
            : [MediaPaths.Avatar(profile.UserId, v, NetworkLimits.AvatarSmall), MediaPaths.Avatar(profile.UserId, v, NetworkLimits.AvatarLarge)];
        foreach (var path in paths)
        {
            try
            {
                await storage.DeleteAsync(MediaPaths.Key(path), ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Suppression du fichier {Path} impossible", path);
            }
        }

        if (banner)
        {
            profile.BannerVersion = null;
            profile.BannerBytes = null;
        }
        else
        {
            profile.AvatarVersion = null;
            profile.AvatarBytes = null;
        }
    }

    private async Task<Profile> TrackedAsync(NetworkCaller caller, CancellationToken ct)
    {
        var user = await people.UserAsync(caller.UserId, ct) ?? throw People.NotFound();
        await people.ProfileAsync(user, ct);
        return await db.Profiles.FirstAsync(p => p.UserId == caller.UserId, ct);
    }

    // ======================= Sections du profil =======================

    public async Task<ProfileResources> ResourcesAsync(NetworkCaller caller, string handle, CancellationToken ct)
    {
        var (_, user) = await people.VisibleByHandleAsync(caller, handle, ct);
        var page = await resources.SharedByAsync(user.Id, 50, ct);
        return new ProfileResources(page.Items, page.Total);
    }

    public async Task<IReadOnlyList<PersonCard>> ConnectionsAsync(NetworkCaller caller, string handle, CancellationToken ct)
    {
        var (profile, user) = await people.VisibleByHandleAsync(caller, handle, ct);
        var self = user.Id == caller.UserId;
        var connected = !self && await people.ConnectedAsync(caller.UserId, user.Id, ct);
        if (!NetworkRules.CanSeeConnections(profile.ConnectionsVisibility, self, connected, caller.IsAdmin))
        {
            throw new NetworkException(403, "connections_hidden", "Cette personne ne montre pas sa liste de connexions.");
        }

        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var ids = (await people.ConnectionIdsAsync(user.Id, ct)).Where(id => !hidden.Contains(id)).ToList();
        var cards = await people.CardsAsync(caller.UserId, ids, ct, hidden);
        return cards.Values.Where(c => c.Handle is not null)
            .OrderBy(c => c.Name, StringComparer.Create(new System.Globalization.CultureInfo("fr-FR"), true)).ToList();
    }

    /// <summary>Signaler un profil, sa photo ou sa bannière : file de l'administration (un signalement actif par compte et par cible).</summary>
    public async Task ReportAsync(NetworkCaller caller, string handle, ProfileReportRequest request, CancellationToken ct)
    {
        if (request.Target is not (NetworkReportTarget.Profil or NetworkReportTarget.Photo or NetworkReportTarget.Banniere))
        {
            throw new NetworkException(400, "invalid_target", "Cible invalide.");
        }

        var (_, user) = await people.VisibleByHandleAsync(caller, handle, ct);
        if (user.Id == caller.UserId)
        {
            throw new NetworkException(400, "own_profile", "Tu ne peux pas signaler ton propre profil.");
        }

        if (await db.Reports.AnyAsync(r => r.Active && r.TargetType == request.Target && r.TargetId == user.Id && r.ReporterId == caller.UserId, ct))
        {
            return;
        }

        db.Reports.Add(new Report
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()),
            TargetType = request.Target,
            TargetId = user.Id,
            TargetUserId = user.Id,
            ReporterId = caller.UserId,
            Reason = request.Reason,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = clock.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Contrôle des images envoyées : JPG ou PNG, 20 Mo au plus (le contenu est vérifié, pas l'extension).</summary>
internal static class ImageInput
{
    public static byte[] Check(byte[] content)
    {
        if (content.LongLength is 0 or > FileLimits.MaxFileBytes)
        {
            throw new NetworkException(413, "file_too_large", "Image trop lourde : 20 Mo au maximum.");
        }

        if (FileSniffer.Detect(content) is not (FileKind.Jpeg or FileKind.Png))
        {
            throw new NetworkException(415, "images_only", "Formats acceptés : JPG et PNG.");
        }

        return content;
    }
}
