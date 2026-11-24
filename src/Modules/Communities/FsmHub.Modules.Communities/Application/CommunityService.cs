using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Groups.Contracts;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Communities.Application;

/// <summary>
/// Clubs (validés par l'administration) et groupes (libres) : création, abonnements, membres, invitations,
/// rôles, passation, suspension. Les droits sont relus en base à chaque action.
/// </summary>
internal sealed partial class CommunityService(
    ICommunitiesDb db,
    IUserDirectory users,
    IGroupLookup groups,
    IFileStorage storage,
    IHourlyQuota quota,
    IBlockList blocks,
    IProfileDirectory profiles,
    CommunityNotifications notifications,
    TimeProvider clock,
    ILogger<CommunityService> logger)
{
    internal static readonly TimeZoneInfo Tunis =
        TimeZoneInfo.TryFindSystemTimeZoneById("Africa/Tunis", out var zone) ? zone : TimeZoneInfo.Utc;

    // ======================= Appelant, accès =======================

    /// <summary>Relu en base : un compte suspendu ou rétrogradé perd ses droits immédiatement.</summary>
    public async Task<CommunityCaller> CallerAsync(Guid userId, CancellationToken ct)
    {
        var me = await users.FindAsync(userId, ct);
        if (me is null || !me.IsActive || (!me.IsVerified && me.Role is "Etudiant" or "Delegue"))
        {
            throw new CommunityException(403, "not_allowed", "Compte non vérifié ou suspendu.");
        }

        var group = me.GroupId is { } g ? await groups.FindAsync(g, ct) : null;
        return new CommunityCaller(me.Id, me.Role, me.FirstName, me.LastName, group?.Program, group?.Level);
    }

    internal Task<CommunityPerson?> PersonAsync(Guid communityId, Guid userId, CancellationToken ct) =>
        db.People.FirstOrDefaultAsync(p => p.CommunityId == communityId && p.UserId == userId, ct);

    /// <summary>
    /// Communauté lisible par l'appelant (sinon 404, sans révéler qu'elle existe) :
    /// club actif pour tous ; club en attente, refusé ou suspendu pour son équipe et l'administration ;
    /// groupe visible actif pour tous ; groupe secret pour ses membres et invités ; suspendu pour ses membres.
    /// </summary>
    internal async Task<(Community Community, CommunityPerson? Me)> ReadableAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Status != CommunityStatus.Supprime, ct) ?? throw NotFound();
        var me = await PersonAsync(id, caller.UserId, ct);
        var member = me?.Membership == Membership.Confirme;
        var team = me is not null && me.Role != CommunityRole.Aucun;
        var allowed = (c.Kind, c.Status) switch
        {
            (_, CommunityStatus.Actif) when c.IsClub || c.Visibility == GroupVisibility.Visible => true,
            (CommunityKind.Groupe, CommunityStatus.Actif) => member || me?.Membership == Membership.Invite || caller.IsPlatformAdmin,
            (CommunityKind.Club, _) => team || member || caller.IsPlatformAdmin,
            _ => member || caller.IsPlatformAdmin,
        };
        return allowed ? (c, me) : throw NotFound();
    }

    internal async Task<(Community Community, CommunityPerson Me)> ManagedAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var (c, me) = await ReadableAsync(caller, id, ct);
        if (me is null || !CommunityPolicy.CanManage(me.Role))
        {
            throw new CommunityException(403, "not_manager", "Réservé aux administrateurs de ce club ou de ce groupe.");
        }

        if (c.Status is not (CommunityStatus.Actif or CommunityStatus.EnAttente))
        {
            throw new CommunityException(409, "community_inactive", "Ce club ou ce groupe est suspendu ou refusé : il ne peut pas être modifié.");
        }

        return (c, me);
    }

    public async Task<Guid> ResolveSlugAsync(CommunityKind kind, string slug, CancellationToken ct) =>
        await db.Communities.Where(c => c.Kind == kind && c.Slug == slug && c.Status != CommunityStatus.Supprime)
            .OrderByDescending(c => c.Status == CommunityStatus.Actif).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct)
        ?? throw NotFound();

    // ======================= Consultation =======================

    public async Task<CommunityPage> ClubsAsync(CommunityCaller caller, string? q, ClubCategory? category, int page, CancellationToken ct)
    {
        var query = db.Communities.AsNoTracking().Where(c => c.Kind == CommunityKind.Club && c.Status == CommunityStatus.Actif);
        if (category is { } cat) query = query.Where(c => c.Category == cat);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var key = CommunityNames.Key(q);
            var like = $"%{q.Trim().Replace("%", "\\%").Replace("_", "\\_")}%";
            query = query.Where(c => c.NameKey.Contains(key) || EF.Functions.ILike(c.Description, like));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(c => c.FollowerCount).ThenBy(c => c.Name)
            .Skip((Math.Max(1, page) - 1) * 24).Take(24).ToListAsync(ct);
        return new CommunityPage(await SummariesAsync(caller, items, ct), total);
    }

    /// <summary>Mes clubs (suivis, membre, équipe, demandes) et mes groupes (membre ou admin).</summary>
    public async Task<IReadOnlyList<CommunitySummary>> MineAsync(CommunityCaller caller, CommunityKind kind, CancellationToken ct)
    {
        var me = caller.UserId;
        var items = await db.Communities.AsNoTracking()
            .Where(c => c.Kind == kind && c.Status != CommunityStatus.Supprime && c.Status != CommunityStatus.Refuse
                && (db.People.Any(p => p.CommunityId == c.Id && p.UserId == me && (p.Membership == Membership.Confirme || p.Role != CommunityRole.Aucun
                        || (kind == CommunityKind.Club && p.Membership == Membership.Declare)))
                    || (kind == CommunityKind.Club && db.Followers.Any(f => f.CommunityId == c.Id && f.UserId == me))
                    || (kind == CommunityKind.Club && c.CreatedBy == me && c.Status == CommunityStatus.EnAttente)))
            .OrderBy(c => c.Name).Take(200).ToListAsync(ct);
        return await SummariesAsync(caller, items, ct);
    }

    /// <summary>Demandes de club de l'appelant (en attente ou refusées, avec motif).</summary>
    public async Task<IReadOnlyList<CommunityDetail>> MyClubRequestsAsync(CommunityCaller caller, CancellationToken ct)
    {
        var items = await db.Communities.AsNoTracking()
            .Where(c => c.Kind == CommunityKind.Club && c.CreatedBy == caller.UserId && (c.Status == CommunityStatus.EnAttente || c.Status == CommunityStatus.Refuse))
            .OrderByDescending(c => c.CreatedAt).Take(20).ToListAsync(ct);
        var result = new List<CommunityDetail>();
        foreach (var c in items) result.Add(await DetailAsync(caller, c, await PersonAsync(c.Id, caller.UserId, ct), ct));
        return result;
    }

    /// <summary>Groupes visibles trouvés par recherche (les groupes secrets n'apparaissent jamais).</summary>
    public async Task<IReadOnlyList<CommunitySummary>> SearchGroupsAsync(CommunityCaller caller, string? q, CancellationToken ct)
    {
        var query = db.Communities.AsNoTracking()
            .Where(c => c.Kind == CommunityKind.Groupe && c.Status == CommunityStatus.Actif && c.Visibility == GroupVisibility.Visible);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var key = CommunityNames.Key(q);
            query = query.Where(c => c.NameKey.Contains(key));
        }

        var items = await query.OrderByDescending(c => c.MemberCount).ThenBy(c => c.Name).Take(30).ToListAsync(ct);
        return await SummariesAsync(caller, items, ct);
    }

    public async Task<CommunityDetail> GetAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var (c, me) = await ReadableAsync(caller, id, ct);
        return await DetailAsync(caller, c, me, ct);
    }

    public async Task<IReadOnlyList<InvitationDto>> InvitationsAsync(CommunityCaller caller, CancellationToken ct)
    {
        var rows = await db.People.AsNoTracking()
            .Where(p => p.UserId == caller.UserId && p.Membership == Membership.Invite)
            .Join(db.Communities.Where(c => c.Status == CommunityStatus.Actif), p => p.CommunityId, c => c.Id, (p, c) => new { p, c })
            .OrderByDescending(x => x.p.InvitedAt).ToListAsync(ct);
        var inviters = await users.FindManyAsync(rows.Where(r => r.p.InvitedBy != null).Select(r => r.p.InvitedBy!.Value), ct);
        var summaries = await SummariesAsync(caller, rows.Select(r => r.c).ToList(), ct);
        return rows.Select((r, i) => new InvitationDto(summaries[i],
            r.p.InvitedBy is { } by && inviters.TryGetValue(by, out var u) ? PersonNames.Display(u.FirstName, u.LastName, u.Role) : "?",
            r.p.InvitedAt ?? r.p.UpdatedAt)).ToList();
    }

    /// <summary>Participations confirmées à des clubs actifs (section « Clubs » du profil).</summary>
    public async Task<IReadOnlyList<MyClubDto>> MyClubsAsync(CommunityCaller caller, CancellationToken ct)
    {
        var rows = await db.People.AsNoTracking()
            .Where(p => p.UserId == caller.UserId && p.Membership == Membership.Confirme)
            .Join(db.Communities.Where(c => c.Kind == CommunityKind.Club && c.Status == CommunityStatus.Actif), p => p.CommunityId, c => c.Id, (p, c) => new { p, c })
            .OrderBy(x => x.c.Name).ToListAsync(ct);
        var logos = await ImageUrlsAsync(rows.Select(r => r.c.ImageId).OfType<Guid>().Distinct().ToList(), ct);
        return rows.Select(r => new MyClubDto(r.c.Id, r.c.Name, r.c.Slug, r.c.ImageId is { } i ? logos.GetValueOrDefault(i) : null,
            r.c.Category, r.p.Role, r.p.Position)).ToList();
    }

    /// <summary>
    /// Membres : confirmés pour tous (si le contenu est visible) ; demandes, déclarations et invitations en plus pour
    /// les administrateurs. Les comptes suspendus n'apparaissent pas (leurs rôles sont conservés).
    /// </summary>
    public async Task<IReadOnlyList<PersonDto>> PeopleAsync(CommunityCaller caller, Guid id, Membership? status, CancellationToken ct)
    {
        var (c, me) = await ReadableAsync(caller, id, ct);
        var manager = me is not null && CommunityPolicy.CanManage(me.Role);
        // L'administration voit la liste (réattribution du rôle de responsable), pas le contenu d'un groupe secret.
        if (!CommunityPolicy.CanSeeContent(c.Kind, me?.Membership ?? Membership.Aucun) && !manager && !caller.IsPlatformAdmin)
        {
            throw new CommunityException(403, "members_only", "Seuls les membres voient la liste des membres.");
        }

        var query = db.People.AsNoTracking().Where(p => p.CommunityId == id);
        if (!manager || status is null || status == Membership.Confirme)
        {
            query = query.Where(p => p.Membership == Membership.Confirme || (c.IsClub && p.Role != CommunityRole.Aucun));
        }
        else
        {
            query = query.Where(p => p.Membership == status);
        }

        var rows = await query.Take(1000).ToListAsync(ct);
        var accounts = await users.FindManyAsync(rows.Select(r => r.UserId), ct);
        var classes = await groups.FindManyAsync(accounts.Values.Where(a => a.GroupId != null).Select(a => a.GroupId!.Value), ct);
        // Photo et lien vers le profil ; jamais pour un compte bloqué (dans un sens ou l'autre) : nom seul.
        var cards = await profiles.CardsAsync(caller.UserId, rows.Select(r => r.UserId), ct);
        return rows
            .Where(r => accounts.TryGetValue(r.UserId, out var a) && a.IsActive)
            .Select(r =>
            {
                var a = accounts[r.UserId];
                var cls = a.GroupId is { } g && classes.TryGetValue(g, out var info) && info.Program is not null ? $"{info.Program} {info.Level}" : null;
                var card = cards.GetValueOrDefault(r.UserId);
                return new PersonDto(r.UserId, PersonNames.Display(a.FirstName, a.LastName, a.Role), a.Role, cls, r.Role, r.Membership, r.Position,
                    r.ConfirmedAt ?? r.RequestedAt ?? r.InvitedAt, r.UserId == caller.UserId, card?.Handle, card?.AvatarUrl);
            })
            .OrderByDescending(p => p.Role).ThenBy(p => p.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), true))
            .ToList();
    }

    // ======================= Création, modification, suppression =======================

    public async Task<CommunityDetail> RequestClubAsync(CommunityCaller caller, CommunityRequest request, CancellationToken ct)
    {
        var pending = await db.Communities.CountAsync(c => c.Kind == CommunityKind.Club && c.CreatedBy == caller.UserId && c.Status == CommunityStatus.EnAttente, ct);
        if (pending >= CommunityLimits.MaxPendingClubRequests)
        {
            throw new CommunityException(409, "too_many_requests", $"Tu as déjà {CommunityLimits.MaxPendingClubRequests} demandes de club en attente.");
        }

        if (request.Category is null)
        {
            throw new CommunityException(400, "category_required", "Choisis une catégorie.");
        }

        return await CreateAsync(caller, CommunityKind.Club, request, ct);
    }

    public async Task<CommunityDetail> CreateGroupAsync(CommunityCaller caller, CommunityRequest request, CancellationToken ct)
    {
        var created = await db.Communities.CountAsync(c => c.Kind == CommunityKind.Groupe && c.CreatedBy == caller.UserId && c.Status != CommunityStatus.Supprime, ct);
        if (created >= CommunityLimits.MaxGroupsCreated)
        {
            throw new CommunityException(409, "group_limit", $"Limite de {CommunityLimits.MaxGroupsCreated} groupes créés par compte atteinte.");
        }

        return await CreateAsync(caller, CommunityKind.Groupe, request with { Visibility = request.Visibility ?? GroupVisibility.Visible }, ct);
    }

    private async Task<CommunityDetail> CreateAsync(CommunityCaller caller, CommunityKind kind, CommunityRequest request, CancellationToken ct)
    {
        var (name, description) = ValidateText(request.Name, request.Description);
        var now = clock.GetUtcNow();
        if (kind == CommunityKind.Club)
        {
            await EnsureClubNameFreeAsync(name, null, ct);
        }

        var c = new Community
        {
            Id = Guid.CreateVersion7(now),
            Kind = kind,
            Name = name,
            NameKey = CommunityNames.Key(name),
            Slug = await UniqueSlugAsync(kind, name, null, ct),
            Description = description,
            Category = kind == CommunityKind.Club ? request.Category : null,
            Contact = kind == CommunityKind.Club ? Trim(request.Contact, CommunityLimits.ContactMax) : null,
            Visibility = kind == CommunityKind.Groupe ? request.Visibility : null,
            Status = kind == CommunityKind.Club ? CommunityStatus.EnAttente : CommunityStatus.Actif,
            CreatedBy = caller.UserId,
            VideoQuotaBytes = CommunityLimits.DefaultVideoQuotaBytes,
            MemberCount = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        c.ImageId = await AttachLogoAsync(caller, c.Id, request.ImageId, ct);
        db.Communities.Add(c);
        var me = new CommunityPerson
        {
            CommunityId = c.Id, UserId = caller.UserId, Role = CommunityRole.Responsable, Membership = Membership.Confirme,
            ConfirmedAt = now, UpdatedAt = now,
        };
        db.People.Add(me);
        await db.SaveChangesAsync(ct);
        LogCreated(kind, c.Id, caller.UserId);
        return await DetailAsync(caller, c, me, ct);
    }

    public async Task<CommunityDetail> UpdateAsync(CommunityCaller caller, Guid id, CommunityRequest request, CancellationToken ct)
    {
        var (c, me) = await ManagedAsync(caller, id, ct);
        var (name, description) = ValidateText(request.Name, request.Description);
        if (c.IsClub && CommunityNames.Key(name) != c.NameKey)
        {
            await EnsureClubNameFreeAsync(name, c.Id, ct);
        }

        if (name != c.Name)
        {
            c.Name = name;
            c.NameKey = CommunityNames.Key(name);
            c.Slug = await UniqueSlugAsync(c.Kind, name, c.Id, ct);
        }

        c.Description = description;
        if (c.IsClub)
        {
            c.Category = request.Category ?? c.Category;
            c.Contact = Trim(request.Contact, CommunityLimits.ContactMax);
        }
        else if (request.Visibility is { } v)
        {
            c.Visibility = v;
        }

        if (request.ImageId != c.ImageId)
        {
            if (c.ImageId is { } previous && await db.Media.FirstOrDefaultAsync(m => m.Id == previous, ct) is { } old)
            {
                old.Attached = false; // ancien logo : effacé par le nettoyage
            }

            c.ImageId = await AttachLogoAsync(caller, c.Id, request.ImageId, ct);
        }

        c.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await DetailAsync(caller, c, me, ct);
    }

    /// <summary>Suppression logique par le responsable (ou le créateur) : contenu masqué, fichiers effacés ensuite.</summary>
    public async Task DeleteAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Status != CommunityStatus.Supprime, ct) ?? throw NotFound();
        var me = await PersonAsync(id, caller.UserId, ct);
        if (me?.Role != CommunityRole.Responsable && !(c.Status == CommunityStatus.EnAttente && c.CreatedBy == caller.UserId))
        {
            throw new CommunityException(403, "owner_only", c.IsClub ? "Seul le responsable peut supprimer le club." : "Seul le créateur peut supprimer le groupe.");
        }

        Log(c.Id, null, caller, CommunityAction.Suppression, null);
        c.Status = CommunityStatus.Supprime;
        c.DeletedAt = clock.GetUtcNow();
        c.UpdatedAt = c.DeletedAt.Value;
        await db.SaveChangesAsync(ct);
    }

    // ======================= Abonnements (clubs) =======================

    public async Task<CommunityDetail> FollowAsync(CommunityCaller caller, Guid id, bool follow, CancellationToken ct)
    {
        var (c, me) = await ReadableAsync(caller, id, ct);
        if (!c.IsClub || c.Status != CommunityStatus.Actif)
        {
            throw new CommunityException(400, "not_followable", "On ne peut suivre qu'un club validé.");
        }

        var existing = await db.Followers.FirstOrDefaultAsync(f => f.CommunityId == id && f.UserId == caller.UserId, ct);
        if (follow && existing is null)
        {
            db.Followers.Add(new ClubFollower { CommunityId = id, UserId = caller.UserId, CreatedAt = clock.GetUtcNow() });
            c.FollowerCount++;
        }
        else if (!follow && existing is not null)
        {
            db.Followers.Remove(existing);
            c.FollowerCount = Math.Max(0, c.FollowerCount - 1);
        }

        await db.SaveChangesAsync(ct);
        return await DetailAsync(caller, c, me, ct);
    }

    // ======================= Appartenance =======================

    /// <summary>Club : « Je suis membre » (avec poste), en attente de confirmation. Idempotent.</summary>
    public async Task<CommunityDetail> DeclareMembershipAsync(CommunityCaller caller, Guid id, MembershipRequest request, CancellationToken ct)
    {
        var (c, me) = await ReadableAsync(caller, id, ct);
        if (!c.IsClub || c.Status != CommunityStatus.Actif)
        {
            throw new CommunityException(400, "not_a_club", "Réservé aux clubs validés.");
        }

        me = await UpsertPersonAsync(id, caller.UserId, me, ct);
        me.Position = Trim(request.Position, CommunityLimits.PositionMax);
        if (me.Membership is not (Membership.Confirme or Membership.Declare))
        {
            me.Membership = Membership.Declare;
            me.RequestedAt = clock.GetUtcNow();
        }

        me.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await DetailAsync(caller, c, me, ct);
    }

    /// <summary>Groupe visible : demande à rejoindre (idempotente ; une invitation en attente est acceptée).</summary>
    public async Task<CommunityDetail> RequestJoinAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var (c, me) = await ReadableAsync(caller, id, ct);
        if (c.IsClub || c.Status != CommunityStatus.Actif)
        {
            throw new CommunityException(400, "not_a_group", "Réservé aux groupes.");
        }

        var now = clock.GetUtcNow();
        if (me?.Membership == Membership.Invite)
        {
            return await RespondToInvitationAsync(caller, id, accept: true, ct);
        }

        if (me?.Membership is Membership.Confirme or Membership.Demande)
        {
            return await DetailAsync(caller, c, me, ct);
        }

        if (c.Visibility == GroupVisibility.Secret)
        {
            throw NotFound();
        }

        if (me?.RejoinBlockedUntil is { } until && until > now)
        {
            throw new CommunityException(409, "rejoin_blocked", $"Tu as été retiré de ce groupe : nouvelle demande possible à partir du {TimeZoneInfo.ConvertTime(until, Tunis):d MMMM}.");
        }

        me = await UpsertPersonAsync(id, caller.UserId, me, ct);
        me.Membership = Membership.Demande;
        me.RequestedAt = now;
        me.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await notifications.JoinRequestAsync(c, caller.UserId, ct);
        return await DetailAsync(caller, c, me, ct);
    }

    /// <summary>Retire sa déclaration ou sa demande (sans quitter un éventuel rôle de rédaction).</summary>
    public async Task CancelRequestAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var me = await PersonAsync(id, caller.UserId, ct);
        if (me?.Membership is Membership.Declare or Membership.Demande)
        {
            me.Membership = Membership.Aucun;
            me.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Invitations dans un groupe (administrateurs), au plus 50 par jour et par compte. Idempotent par personne.</summary>
    public async Task<IReadOnlyList<InviteResult>> InviteAsync(CommunityCaller caller, Guid id, InviteRequest request, CancellationToken ct)
    {
        var (c, _) = await ManagedAsync(caller, id, ct);
        if (c.IsClub)
        {
            throw new CommunityException(400, "not_a_group", "Les invitations concernent les groupes.");
        }

        var targets = (request.UserIds ?? []).Distinct().Where(u => u != caller.UserId).Take(20).ToList();
        var now = clock.GetUtcNow();
        var dayStart = StartOfDay(now);
        var sentToday = await db.People.CountAsync(p => p.InvitedBy == caller.UserId && p.InvitedAt >= dayStart, ct);
        var accounts = await users.FindManyAsync(targets, ct);
        var rows = await db.People.Where(p => p.CommunityId == id && targets.Contains(p.UserId)).ToListAsync(ct);
        var results = new List<InviteResult>();
        foreach (var userId in targets)
        {
            var row = rows.FirstOrDefault(r => r.UserId == userId);
            if (!accounts.TryGetValue(userId, out var account) || !account.IsActive || !account.IsVerified)
            {
                results.Add(new InviteResult(userId, "Unavailable"));
                continue;
            }

            switch (row?.Membership)
            {
                case Membership.Confirme:
                    results.Add(new InviteResult(userId, "AlreadyMember"));
                    continue;
                case Membership.Invite:
                    results.Add(new InviteResult(userId, "AlreadyInvited"));
                    continue;
                case Membership.Demande:
                    Confirm(c, row, now);
                    results.Add(new InviteResult(userId, "Confirmed"));
                    continue;
            }

            if (row?.InvitesIgnored == true)
            {
                results.Add(new InviteResult(userId, "Unavailable"));
                continue;
            }

            if (sentToday >= CommunityLimits.DailyInvitations)
            {
                results.Add(new InviteResult(userId, "DailyLimit"));
                continue;
            }

            row ??= AddPerson(id, userId);
            row.Membership = Membership.Invite;
            row.InvitedBy = caller.UserId;
            row.InvitedAt = now;
            row.UpdatedAt = now;
            sentToday++;
            results.Add(new InviteResult(userId, "Invited"));
        }

        await db.SaveChangesAsync(ct);
        await notifications.InvitationAsync(c, results.Where(r => r.Outcome == "Invited").Select(r => r.UserId).ToList(), caller.UserId, ct);
        foreach (var accepted in results.Where(r => r.Outcome == "Confirmed"))
        {
            await notifications.MembershipAsync(c, accepted.UserId, confirmed: true, caller.UserId, ct);
        }

        if (results.Any(r => r.Outcome == "DailyLimit") && results.All(r => r.Outcome is "DailyLimit" or "Unavailable"))
        {
            throw new CommunityException(429, "invitation_limit", $"Limite de {CommunityLimits.DailyInvitations} invitations par jour atteinte.");
        }

        return results;
    }

    /// <summary>Accepter ou refuser une invitation (jamais d'ajout forcé).</summary>
    public async Task<CommunityDetail> RespondToInvitationAsync(CommunityCaller caller, Guid id, bool accept, CancellationToken ct)
    {
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Status == CommunityStatus.Actif, ct) ?? throw NotFound();
        var me = await PersonAsync(id, caller.UserId, ct);
        if (me?.Membership != Membership.Invite)
        {
            if (me?.Membership == Membership.Confirme) return await DetailAsync(caller, c, me, ct);
            throw new CommunityException(404, "invitation_not_found", "Invitation introuvable ou déjà traitée.");
        }

        var now = clock.GetUtcNow();
        if (accept)
        {
            Confirm(c, me, now);
        }
        else
        {
            me.Membership = Membership.Aucun;
            me.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
        return await DetailAsync(caller, c, me, ct);
    }

    /// <summary>Ignorer définitivement les invitations de ce groupe.</summary>
    public async Task IgnoreInvitationsAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Kind == CommunityKind.Groupe, ct) ?? throw NotFound();
        var me = await UpsertPersonAsync(c.Id, caller.UserId, await PersonAsync(id, caller.UserId, ct), ct);
        if (me.Membership == Membership.Invite) me.Membership = Membership.Aucun;
        me.InvitesIgnored = true;
        me.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    // ======================= Gestion des membres =======================

    public async Task ConfirmAsync(CommunityCaller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (c, _) = await ManagedAsync(caller, id, ct);
        var row = await PersonAsync(id, userId, ct);
        if (row?.Membership == Membership.Confirme) return;
        if (row?.Membership is not (Membership.Declare or Membership.Demande))
        {
            throw new CommunityException(404, "request_not_found", "Aucune demande en attente pour cette personne.");
        }

        Confirm(c, row, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await notifications.MembershipAsync(c, userId, confirmed: true, caller.UserId, ct);
    }

    public async Task RefuseAsync(CommunityCaller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (c, _) = await ManagedAsync(caller, id, ct);
        var row = await PersonAsync(id, userId, ct);
        if (row?.Membership is Membership.Declare or Membership.Demande or Membership.Invite)
        {
            var declared = row.Membership == Membership.Declare;
            row.Membership = Membership.Aucun;
            row.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
            if (c.IsClub && declared)
            {
                await notifications.MembershipAsync(c, userId, confirmed: false, caller.UserId, ct);
            }
        }
    }

    /// <summary>
    /// Retirer un membre (et son rôle). Le responsable ne peut pas être retiré ; un administrateur ne peut retirer
    /// que des membres et des rédacteurs. Groupe : pas de nouvelle demande pendant 30 jours.
    /// </summary>
    public async Task RemoveMemberAsync(CommunityCaller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (c, me) = await ManagedAsync(caller, id, ct);
        var row = await PersonAsync(id, userId, ct) ?? throw new CommunityException(404, "person_not_found", "Cette personne n'est pas membre.");
        if (userId == caller.UserId)
        {
            throw new CommunityException(400, "use_leave", "Pour partir, utilise « Quitter ».");
        }

        if (row.Role == CommunityRole.Responsable || (row.Role == CommunityRole.Admin && me.Role != CommunityRole.Responsable))
        {
            throw new CommunityException(403, "cannot_remove", "Seul le responsable peut retirer un administrateur ; le responsable ne peut pas être retiré.");
        }

        var now = clock.GetUtcNow();
        if (row.Membership == Membership.Confirme) c.MemberCount = Math.Max(0, c.MemberCount - 1);
        row.Membership = Membership.Aucun;
        row.Role = CommunityRole.Aucun;
        row.Position = null;
        if (!c.IsClub) row.RejoinBlockedUntil = now + CommunityLimits.RejoinCooldown;
        row.UpdatedAt = now;
        Log(id, userId, caller, CommunityAction.RetraitMembre, null);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Rôles : le responsable nomme ou retire les administrateurs ; les administrateurs nomment les rédacteurs (clubs).
    /// La personne doit être membre confirmée.
    /// </summary>
    public async Task SetRoleAsync(CommunityCaller caller, Guid id, Guid userId, CommunityRole role, CancellationToken ct)
    {
        var (c, me) = await ManagedAsync(caller, id, ct);
        if (role == CommunityRole.Responsable)
        {
            throw new CommunityException(400, "use_transfer", "Pour changer de responsable, utilise la passation.");
        }

        if (role == CommunityRole.Redacteur && !c.IsClub)
        {
            throw new CommunityException(400, "invalid_role", "Le rôle de rédacteur n'existe que dans les clubs.");
        }

        var row = await PersonAsync(id, userId, ct);
        if (row is null || row.Membership != Membership.Confirme)
        {
            throw new CommunityException(400, "not_member", "La personne doit d'abord être membre confirmé.");
        }

        if (row.Role == CommunityRole.Responsable)
        {
            throw new CommunityException(403, "cannot_change_owner", "Le rôle du responsable se change par une passation.");
        }

        var touchesAdmin = role == CommunityRole.Admin || row.Role == CommunityRole.Admin;
        if (touchesAdmin && me.Role != CommunityRole.Responsable)
        {
            throw new CommunityException(403, "owner_only", "Seul le responsable nomme ou retire les administrateurs.");
        }

        row.Role = role;
        row.UpdatedAt = clock.GetUtcNow();
        Log(id, userId, caller, CommunityAction.ChangementRole, role.ToString());
        await db.SaveChangesAsync(ct);
        await notifications.RoleAsync(c, userId, role, caller.UserId, ct);
    }

    /// <summary>Passation : le responsable (ou créateur) transmet son rôle à un membre confirmé et devient administrateur.</summary>
    public async Task TransferAsync(CommunityCaller caller, Guid id, Guid userId, CancellationToken ct)
    {
        var (c, me) = await ManagedAsync(caller, id, ct);
        if (me.Role != CommunityRole.Responsable)
        {
            throw new CommunityException(403, "owner_only", "Seul le responsable peut transmettre son rôle.");
        }

        await HandOverAsync(c, me, userId, caller, ct);
        await notifications.RoleAsync(c, userId, CommunityRole.Responsable, caller.UserId, ct);
    }

    /// <summary>
    /// Quitter (rôle et appartenance). Le responsable et le dernier administrateur doivent d'abord transférer leur rôle.
    /// Un club : l'abonnement est conservé (indépendant).
    /// </summary>
    public async Task LeaveAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Status != CommunityStatus.Supprime, ct) ?? throw NotFound();
        var me = await PersonAsync(id, caller.UserId, ct);
        if (me is null || (me.Membership == Membership.Aucun && me.Role == CommunityRole.Aucun))
        {
            return;
        }

        var otherManagers = await db.People.CountAsync(p => p.CommunityId == id && p.UserId != caller.UserId
            && (p.Role == CommunityRole.Admin || p.Role == CommunityRole.Responsable), ct);
        if (CommunityPolicy.MustTransferBeforeLeaving(me.Role, otherManagers))
        {
            throw new CommunityException(409, "must_transfer", me.Role == CommunityRole.Responsable
                ? "Transmets d'abord ton rôle de responsable à un membre (Gérer → Membres → Passation)."
                : "Tu es le dernier administrateur : nomme un autre administrateur avant de partir.");
        }

        if (me.Membership == Membership.Confirme) c.MemberCount = Math.Max(0, c.MemberCount - 1);
        me.Membership = Membership.Aucun;
        me.Role = CommunityRole.Aucun;
        me.Position = null;
        me.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    // ======================= Recherche de comptes (invitations) =======================

    /// <summary>3 caractères minimum, 10 résultats, 30 recherches par heure. Nom affiché et filière / niveau, jamais l'e-mail.</summary>
    public async Task<IReadOnlyList<UserSearchResult>> SearchUsersAsync(CommunityCaller caller, string? q, CancellationToken ct)
    {
        var text = (q ?? string.Empty).Trim();
        if (text.Length < CommunityLimits.SearchMinChars)
        {
            throw new CommunityException(400, "query_too_short", $"Tape au moins {CommunityLimits.SearchMinChars} caractères.");
        }

        if (!await quota.TryAcquireAsync("user-search", caller.UserId, CommunityLimits.HourlySearches))
        {
            throw new CommunityException(429, "search_rate_limited", $"Au plus {CommunityLimits.HourlySearches} recherches par heure : réessaie plus tard.");
        }

        var hidden = await blocks.HiddenForAsync(caller.UserId, ct);
        var found = (await users.SearchAsync(text, CommunityLimits.SearchMaxResults + 1 + hidden.Count, ct))
            .Where(u => u.Id != caller.UserId && !hidden.Contains(u.Id)).Take(CommunityLimits.SearchMaxResults).ToList();
        var classes = await groups.FindManyAsync(found.Where(u => u.GroupId != null).Select(u => u.GroupId!.Value), ct);
        return found.Select(u => new UserSearchResult(u.Id, PersonNames.Display(u.FirstName, u.LastName, u.Role),
            u.GroupId is { } g && classes.TryGetValue(g, out var info) && info.Program is not null ? $"{info.Program} {info.Level}"
                : u.Role == "Enseignant" ? "Enseignant" : null)).ToList();
    }

    // ======================= Administration de la plateforme =======================

    public async Task<IReadOnlyList<CommunityDetail>> AdminListAsync(CommunityCaller caller, CommunityStatus? status, CommunityKind? kind, string? q, CancellationToken ct)
    {
        EnsurePlatformAdmin(caller);
        var query = db.Communities.AsNoTracking().Where(c => c.Status != CommunityStatus.Supprime);
        if (status is { } s) query = query.Where(c => c.Status == s);
        if (kind is { } k) query = query.Where(c => c.Kind == k);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var key = CommunityNames.Key(q);
            query = query.Where(c => c.NameKey.Contains(key));
        }

        var items = await query.OrderBy(c => c.Status == CommunityStatus.EnAttente ? 0 : 1).ThenByDescending(c => c.CreatedAt).Take(200).ToListAsync(ct);
        var result = new List<CommunityDetail>();
        foreach (var c in items) result.Add(await DetailAsync(caller, c, await PersonAsync(c.Id, caller.UserId, ct), ct));
        return result;
    }

    public async Task<CommunityDetail> ApproveAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        EnsurePlatformAdmin(caller);
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Kind == CommunityKind.Club && x.Status == CommunityStatus.EnAttente, ct)
            ?? throw new CommunityException(404, "request_not_found", "Demande de club introuvable ou déjà traitée.");
        await EnsureClubNameFreeAsync(c.Name, c.Id, ct);
        c.Status = CommunityStatus.Actif;
        c.StatusReason = null;
        c.UpdatedAt = clock.GetUtcNow();
        Log(id, null, caller, CommunityAction.Validation, null);
        await db.SaveChangesAsync(ct);
        await notifications.ClubDecisionAsync(c, approved: true, null, caller.UserId, ct);
        return await DetailAsync(caller, c, null, ct);
    }

    public async Task<CommunityDetail> RejectAsync(CommunityCaller caller, Guid id, string? reason, CancellationToken ct)
    {
        EnsurePlatformAdmin(caller);
        var note = RequireNote(reason, "Indique le motif du refus.");
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Kind == CommunityKind.Club && x.Status == CommunityStatus.EnAttente, ct)
            ?? throw new CommunityException(404, "request_not_found", "Demande de club introuvable ou déjà traitée.");
        c.Status = CommunityStatus.Refuse;
        c.StatusReason = note;
        c.UpdatedAt = clock.GetUtcNow();
        Log(id, null, caller, CommunityAction.Refus, note);
        await db.SaveChangesAsync(ct);
        await notifications.ClubDecisionAsync(c, approved: false, note, caller.UserId, ct);
        return await DetailAsync(caller, c, null, ct);
    }

    public async Task<CommunityDetail> SuspendAsync(CommunityCaller caller, Guid id, string? reason, bool suspend, CancellationToken ct)
    {
        EnsurePlatformAdmin(caller);
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw NotFound();
        if (suspend)
        {
            var note = RequireNote(reason, "Indique pourquoi ce club ou ce groupe est suspendu.");
            if (c.Status != CommunityStatus.Actif) throw new CommunityException(409, "not_active", "Seul un club ou un groupe actif peut être suspendu.");
            c.Status = CommunityStatus.Suspendu;
            c.StatusReason = note;
            Log(id, null, caller, CommunityAction.Suspension, note);
        }
        else
        {
            if (c.Status != CommunityStatus.Suspendu) throw new CommunityException(409, "not_suspended", "Ce club ou ce groupe n'est pas suspendu.");
            c.Status = CommunityStatus.Actif;
            c.StatusReason = null;
            Log(id, null, caller, CommunityAction.Reactivation, Trim(reason, 500));
        }

        c.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return await DetailAsync(caller, c, null, ct);
    }

    /// <summary>Le responsable est parti ou inactif : l'administration réattribue le rôle à un membre confirmé (tracé).</summary>
    public async Task<CommunityDetail> ReassignOwnerAsync(CommunityCaller caller, Guid id, Guid userId, string? reason, CancellationToken ct)
    {
        EnsurePlatformAdmin(caller);
        var c = await db.Communities.FirstOrDefaultAsync(x => x.Id == id && x.Status != CommunityStatus.Supprime, ct) ?? throw NotFound();
        var current = await db.People.FirstOrDefaultAsync(p => p.CommunityId == id && p.Role == CommunityRole.Responsable, ct);
        await HandOverAsync(c, current, userId, caller, ct, RequireNote(reason, "Indique pourquoi le rôle est réattribué."));
        return await DetailAsync(caller, c, null, ct);
    }

    public async Task<IReadOnlyList<CommunityLogDto>> HistoryAsync(CommunityCaller caller, Guid id, CancellationToken ct)
    {
        if (!caller.IsPlatformAdmin)
        {
            await ManagedAsync(caller, id, ct);
        }

        return await db.Logs.AsNoTracking().Where(l => l.CommunityId == id).OrderByDescending(l => l.CreatedAt).Take(200)
            .Select(l => new CommunityLogDto(l.Action, l.ActorName, l.Note, l.CreatedAt)).ToListAsync(ct);
    }

    // ======================= Utilitaires =======================

    private async Task HandOverAsync(Community c, CommunityPerson? current, Guid userId, CommunityCaller caller, CancellationToken ct, string? note = null)
    {
        var target = await PersonAsync(c.Id, userId, ct);
        var account = await users.FindAsync(userId, ct);
        if (target?.Membership != Membership.Confirme || account is null || !account.IsActive)
        {
            throw new CommunityException(400, "not_member", "Le nouveau responsable doit être un membre confirmé, avec un compte actif.");
        }

        if (current is not null && current.UserId == userId)
        {
            return;
        }

        var now = clock.GetUtcNow();
        if (current is not null)
        {
            current.Role = CommunityRole.Admin;
            current.UpdatedAt = now;
        }

        target.Role = CommunityRole.Responsable;
        target.UpdatedAt = now;
        Log(c.Id, userId, caller, CommunityAction.Passation, note ?? $"Nouveau responsable : {PersonNames.Display(account.FirstName, account.LastName, account.Role)}");
        await db.SaveChangesAsync(ct);
    }

    private void Confirm(Community c, CommunityPerson row, DateTimeOffset now)
    {
        if (row.Membership != Membership.Confirme) c.MemberCount++;
        row.Membership = Membership.Confirme;
        row.ConfirmedAt = now;
        row.RejoinBlockedUntil = null;
        row.UpdatedAt = now;
    }

    private async Task<CommunityPerson> UpsertPersonAsync(Guid communityId, Guid userId, CommunityPerson? existing, CancellationToken ct)
    {
        if (existing is not null)
        {
            return db.People.Local.FirstOrDefault(p => p.CommunityId == communityId && p.UserId == userId)
                ?? await db.People.FirstAsync(p => p.CommunityId == communityId && p.UserId == userId, ct);
        }

        return AddPerson(communityId, userId);
    }

    private CommunityPerson AddPerson(Guid communityId, Guid userId)
    {
        var row = new CommunityPerson { CommunityId = communityId, UserId = userId, UpdatedAt = clock.GetUtcNow() };
        db.People.Add(row);
        return row;
    }

    internal void Log(Guid communityId, Guid? targetId, CommunityCaller caller, CommunityAction action, string? note) =>
        db.Logs.Add(new CommunityLog
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()),
            CommunityId = communityId,
            TargetId = targetId,
            ActorId = caller.UserId,
            ActorName = $"{caller.FirstName} {caller.LastName} ({(caller.IsPlatformAdmin ? "administration" : "gestion")})",
            Action = action,
            Note = note,
            CreatedAt = clock.GetUtcNow(),
        });

    private async Task EnsureClubNameFreeAsync(string name, Guid? except, CancellationToken ct)
    {
        var key = CommunityNames.Key(name);
        var taken = await db.Communities.AnyAsync(c => c.Kind == CommunityKind.Club && c.Id != except && c.NameKey == key
            && (c.Status == CommunityStatus.EnAttente || c.Status == CommunityStatus.Actif || c.Status == CommunityStatus.Suspendu), ct);
        if (taken)
        {
            throw new CommunityException(409, "name_taken", "Un club porte déjà ce nom (les accents et majuscules ne comptent pas).");
        }
    }

    private async Task<string> UniqueSlugAsync(CommunityKind kind, string name, Guid? except, CancellationToken ct)
    {
        var baseSlug = CommunityNames.Slug(name);
        var taken = await db.Communities.Where(c => c.Kind == kind && c.Id != except && c.Slug.StartsWith(baseSlug)).Select(c => c.Slug).ToListAsync(ct);
        if (!taken.Contains(baseSlug)) return baseSlug;
        for (var i = 2; ; i++)
        {
            var candidate = $"{baseSlug}-{i}";
            if (!taken.Contains(candidate)) return candidate;
        }
    }

    private async Task<Guid?> AttachLogoAsync(CommunityCaller caller, Guid communityId, Guid? imageId, CancellationToken ct)
    {
        if (imageId is null) return null;
        var media = await db.Media.FirstOrDefaultAsync(m => m.Id == imageId && m.Kind == MediaKind.Logo && !m.BlobDeleted, ct);
        if (media is null || (media.UploadedBy != caller.UserId && media.CommunityId != communityId))
        {
            throw new CommunityException(404, "image_not_found", "Image introuvable : renvoie-la.");
        }

        media.CommunityId = communityId;
        media.Attached = true;
        return media.Id;
    }

    internal async Task<string?> ImageUrlAsync(Guid? imageId, CancellationToken ct)
    {
        if (imageId is null) return null;
        var key = await db.Media.AsNoTracking().Where(m => m.Id == imageId && !m.BlobDeleted).Select(m => m.StorageKey).FirstOrDefaultAsync(ct);
        return key is null ? null : await storage.GetPresignedDownloadUrlAsync(key, CommunityLimits.MediaUrlValidity, inline: true, contentType: ImageType(key));
    }

    /// <summary>Images envoyées avant le passage au WebP : JPEG ou PNG (d'après l'extension).</summary>
    private static string ImageType(string key) =>
        key.EndsWith(".webp", StringComparison.Ordinal) ? "image/webp" : key.EndsWith(".png", StringComparison.Ordinal) ? "image/png" : "image/jpeg";

    /// <summary>Logos de plusieurs communautés en une requête (liens signés calculés localement).</summary>
    internal async Task<Dictionary<Guid, string>> ImageUrlsAsync(IReadOnlyCollection<Guid> imageIds, CancellationToken ct)
    {
        var keys = imageIds.Count == 0 ? [] : await db.Media.AsNoTracking().Where(m => imageIds.Contains(m.Id) && !m.BlobDeleted && m.StorageKey != null)
            .Select(m => new { m.Id, m.StorageKey }).ToListAsync(ct);
        var result = new Dictionary<Guid, string>();
        foreach (var k in keys)
        {
            result[k.Id] = await storage.GetPresignedDownloadUrlAsync(k.StorageKey!, CommunityLimits.MediaUrlValidity, inline: true, contentType: ImageType(k.StorageKey!));
        }

        return result;
    }

    internal async Task<List<CommunitySummary>> SummariesAsync(CommunityCaller caller, IReadOnlyList<Community> items, CancellationToken ct)
    {
        var ids = items.Select(c => c.Id).ToList();
        var mine = await db.People.AsNoTracking().Where(p => ids.Contains(p.CommunityId) && p.UserId == caller.UserId).ToDictionaryAsync(p => p.CommunityId, ct);
        var follows = (await db.Followers.AsNoTracking().Where(f => ids.Contains(f.CommunityId) && f.UserId == caller.UserId).Select(f => f.CommunityId).ToListAsync(ct)).ToHashSet();
        var logos = await ImageUrlsAsync(items.Select(c => c.ImageId).OfType<Guid>().Distinct().ToList(), ct);
        var result = new List<CommunitySummary>();
        foreach (var c in items)
        {
            mine.TryGetValue(c.Id, out var p);
            result.Add(new CommunitySummary(c.Id, c.Kind, c.Name, c.Slug, c.ImageId is { } i ? logos.GetValueOrDefault(i) : null, c.Category, c.Visibility, c.Status,
                c.Description.Length <= 160 ? c.Description : c.Description[..160].TrimEnd() + "…", c.FollowerCount, c.MemberCount,
                follows.Contains(c.Id), p?.Role ?? CommunityRole.Aucun, p?.Membership ?? Membership.Aucun));
        }

        return result;
    }

    internal async Task<CommunityDetail> DetailAsync(CommunityCaller caller, Community c, CommunityPerson? me, CancellationToken ct)
    {
        var summary = (await SummariesAsync(caller, [c], ct))[0];
        var role = me?.Role ?? CommunityRole.Aucun;
        var membership = me?.Membership ?? Membership.Aucun;
        var manager = CommunityPolicy.CanManage(role);
        var active = c.Status == CommunityStatus.Actif;
        return new CommunityDetail(
            summary,
            c.Description,
            c.Contact,
            c.Status is CommunityStatus.Refuse or CommunityStatus.Suspendu ? c.StatusReason : null,
            active && CommunityPolicy.CanSeeContent(c.Kind, membership),
            active && CommunityPolicy.CanPublish(c.Kind, role, membership),
            manager,
            active && c.IsClub && role != CommunityRole.Aucun,
            manager && c.IsClub ? c.VideoUsedBytes : null,
            manager && c.IsClub ? c.VideoQuotaBytes : null,
            me?.RejoinBlockedUntil > clock.GetUtcNow() ? me.RejoinBlockedUntil : null,
            c.CreatedAt,
            c.ImageId);
    }

    private static (string Name, string Description) ValidateText(string? name, string? description)
    {
        var n = string.Join(' ', (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (n.Length is < CommunityLimits.NameMin or > CommunityLimits.NameMax || CommunityNames.Key(n).Length < 2)
        {
            throw new CommunityException(400, "invalid_name", $"Le nom doit faire entre {CommunityLimits.NameMin} et {CommunityLimits.NameMax} caractères.");
        }

        var d = (description ?? string.Empty).Replace("\r\n", "\n").Trim();
        if (d.Length is 0 or > CommunityLimits.DescriptionMax)
        {
            throw new CommunityException(400, "invalid_description", $"La description est obligatoire et limitée à {CommunityLimits.DescriptionMax} caractères.");
        }

        return (n, d);
    }

    private static string RequireNote(string? note, string message) =>
        Trim(note, 500) ?? throw new CommunityException(400, "reason_required", message);

    internal static string? Trim(string? value, int max)
    {
        var v = value?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length <= max ? v : v[..max];
    }

    internal static void EnsurePlatformAdmin(CommunityCaller caller)
    {
        if (!caller.IsPlatformAdmin) throw new CommunityException(403, "admin_only", "Réservé à l'administration.");
    }

    internal static DateTimeOffset StartOfDay(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Tunis);
        return new DateTimeOffset(local.Date, local.Offset).ToUniversalTime();
    }

    internal static CommunityException NotFound() => new(404, "community_not_found", "Club ou groupe introuvable.");

    [LoggerMessage(Level = LogLevel.Information, Message = "{Kind} {CommunityId} créé par {UserId}.")]
    private partial void LogCreated(CommunityKind kind, Guid communityId, Guid userId);
}
