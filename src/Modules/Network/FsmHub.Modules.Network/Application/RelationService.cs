using FsmHub.Modules.Communities.Contracts;
using FsmHub.Modules.Network.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Network.Application;

/// <summary>
/// Connexions mutuelles, demandes (petit mot, accepter, refuser, ignorer, retirer), blocages et suggestions.
/// Limites : 50 demandes par jour, 300 en attente, 30 jours après un refus ; demandes croisées : une seule connexion.
/// </summary>
internal sealed class RelationService(INetworkDb db, People people, IClubDirectory clubs, NetworkNotifications notifications, TimeProvider clock)
{
    // ======================= Connexions =======================

    public async Task<IReadOnlyList<ConnectionDto>> ConnectionsAsync(NetworkCaller caller, string? q, CancellationToken ct)
    {
        var rows = await db.Connections.AsNoTracking()
            .Where(c => c.UserA == caller.UserId || c.UserB == caller.UserId)
            .Select(c => new { Id = c.UserA == caller.UserId ? c.UserB : c.UserA, c.CreatedAt })
            .ToListAsync(ct);
        var cards = await people.CardsAsync(caller.UserId, rows.Select(r => r.Id), ct);
        return Filter(rows.Where(r => cards.TryGetValue(r.Id, out var c) && c.Handle is not null).Select(r => new ConnectionDto(cards[r.Id], r.CreatedAt)), q)
            .OrderBy(c => c.Person.Name, StringComparer.Create(new System.Globalization.CultureInfo("fr-FR"), true))
            .ToList();
    }

    public async Task RemoveConnectionAsync(NetworkCaller caller, Guid userId, CancellationToken ct)
    {
        var (low, high) = NetworkRules.Pair(caller.UserId, userId);
        await db.Connections.Where(c => c.UserA == low && c.UserB == high).ExecuteDeleteAsync(ct);
    }

    public async Task<NetworkSummary> SummaryAsync(NetworkCaller caller, CancellationToken ct)
    {
        var expiry = clock.GetUtcNow() - NetworkLimits.RequestLifetime;
        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var received = await db.Requests.AsNoTracking()
            .Where(r => r.RecipientId == caller.UserId && r.Status == RequestStatus.EnAttente && r.CreatedAt > expiry)
            .Select(r => r.SenderId).ToListAsync(ct);
        var connections = await people.ConnectionIdsAsync(caller.UserId, ct);
        var accounts = await people.UsersAsync(connections, ct);
        return new NetworkSummary(received.Count(id => !hidden.Contains(id)), accounts.Values.Count(a => a.IsActive && !hidden.Contains(a.Id)));
    }

    // ======================= Demandes =======================

    public async Task<IReadOnlyList<RequestDto>> RequestsAsync(NetworkCaller caller, RequestDirection direction, CancellationToken ct)
    {
        var expiry = clock.GetUtcNow() - NetworkLimits.RequestLifetime;
        // Reçues : en attente seulement (une demande ignorée disparaît). Envoyées : en attente ou ignorées (l'expéditeur n'est pas prévenu).
        var query = direction == RequestDirection.Recues
            ? db.Requests.Where(r => r.RecipientId == caller.UserId && r.Status == RequestStatus.EnAttente)
            : db.Requests.Where(r => r.SenderId == caller.UserId && (r.Status == RequestStatus.EnAttente || r.Status == RequestStatus.Ignoree));
        var rows = await query.AsNoTracking().Where(r => r.CreatedAt > expiry).OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
        var other = (ConnectionRequest r) => direction == RequestDirection.Recues ? r.SenderId : r.RecipientId;
        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var cards = await people.CardsAsync(caller.UserId, rows.Select(other), ct, hidden);
        return rows.Where(r => !hidden.Contains(other(r)) && cards.ContainsKey(other(r)))
            .Select(r => new RequestDto(r.Id, cards[other(r)], r.Message, r.CreatedAt,
                direction == RequestDirection.Envoyees ? RequestStatus.EnAttente : r.Status))
            .ToList();
    }

    /// <summary>
    /// Envoie une demande. Si la personne m'avait déjà envoyé une demande, la connexion est faite directement
    /// (demandes croisées : une seule connexion). 404 si l'un des deux a bloqué l'autre.
    /// </summary>
    public async Task<SendResult> SendAsync(NetworkCaller caller, SendRequest request, CancellationToken ct)
    {
        if (request.UserId == caller.UserId)
        {
            throw new NetworkException(400, "self_request", "Tu ne peux pas te connecter avec toi-même.");
        }

        var target = await people.TargetAsync(request.UserId, ct);
        if (await people.IsBlockedEitherWayAsync(caller.UserId, target.Id, ct))
        {
            throw People.NotFound();
        }

        if (await people.ConnectedAsync(caller.UserId, target.Id, ct))
        {
            throw new NetworkException(409, "already_connected", "Vous êtes déjà connectés.");
        }

        var now = clock.GetUtcNow();
        var (low, high) = NetworkRules.Pair(caller.UserId, target.Id);
        var open = await OpenRequestAsync(low, high, now, ct);
        if (open is not null)
        {
            if (open.RecipientId == caller.UserId)
            {
                await AcceptAsync(open, now, ct);
                return new SendResult(open.Id, true);
            }

            return new SendResult(open.Id, false); // déjà envoyée : rien à faire
        }

        var block = await RequestBlockerAsync(caller, target.Id, now, ct);
        if (block is not null)
        {
            throw block;
        }

        var message = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim();
        var entity = new ConnectionRequest
        {
            Id = Guid.CreateVersion7(now),
            SenderId = caller.UserId,
            RecipientId = target.Id,
            PairLow = low,
            PairHigh = high,
            Message = message,
            Status = RequestStatus.EnAttente,
            CreatedAt = now,
        };
        db.Requests.Add(entity);
        try
        {
            await db.SaveChangesAsync(ct);
            await notifications.RequestReceivedAsync(caller.UserId, target.Id, ct);
            return new SendResult(entity.Id, false);
        }
        catch (DbUpdateException)
        {
            // Deux demandes croisées au même instant : l'index unique n'en garde qu'une ; on l'accepte si elle vient de l'autre.
            db.Entry(entity).State = EntityState.Detached;
            var existing = await OpenRequestAsync(low, high, now, ct) ?? throw new NetworkException(409, "request_conflict", "Réessaie dans un instant.");
            if (existing.RecipientId == caller.UserId)
            {
                await AcceptAsync(existing, now, ct);
                return new SendResult(existing.Id, true);
            }

            return new SendResult(existing.Id, false);
        }
    }

    /// <summary>Pourquoi je ne peux pas envoyer de demande à ce compte (null : c'est possible).</summary>
    public async Task<NetworkException?> RequestBlockerAsync(NetworkCaller caller, Guid targetId, DateTimeOffset now, CancellationToken ct)
    {
        var declined = await db.Requests.AsNoTracking()
            .Where(r => r.SenderId == caller.UserId && r.RecipientId == targetId && r.Status == RequestStatus.Refusee && r.AnsweredAt > now - NetworkLimits.DeclineCooldown)
            .OrderByDescending(r => r.AnsweredAt).Select(r => r.AnsweredAt).FirstOrDefaultAsync(ct);
        if (declined is { } at)
        {
            return new CooldownException(at + NetworkLimits.DeclineCooldown);
        }

        var policy = await db.Profiles.AsNoTracking().Where(p => p.UserId == targetId).Select(p => (RequestPolicy?)p.RequestPolicy).FirstOrDefaultAsync(ct);
        if (policy == RequestPolicy.ConnexionsDeMesConnexions && !await HasMutualAsync(caller.UserId, targetId, ct))
        {
            return new NetworkException(403, "request_not_allowed", "Cette personne n'accepte que les demandes des connexions de ses connexions.");
        }

        if (await db.Requests.CountAsync(r => r.SenderId == caller.UserId && r.CreatedAt > now - TimeSpan.FromDays(1), ct) >= NetworkLimits.RequestsPerDay)
        {
            return new NetworkException(429, "daily_request_limit", $"{NetworkLimits.RequestsPerDay} demandes par jour au plus : réessaie demain.");
        }

        var expiry = now - NetworkLimits.RequestLifetime;
        if (await db.Requests.CountAsync(r => r.SenderId == caller.UserId && (r.Status == RequestStatus.EnAttente || r.Status == RequestStatus.Ignoree) && r.CreatedAt > expiry, ct)
            >= NetworkLimits.PendingMax)
        {
            return new NetworkException(429, "pending_limit", $"{NetworkLimits.PendingMax} demandes en attente au plus : retire des demandes anciennes.");
        }

        return null;
    }

    public async Task AcceptAsync(NetworkCaller caller, Guid requestId, CancellationToken ct)
    {
        var r = await ReceivedAsync(caller, requestId, ct);
        await AcceptAsync(r, clock.GetUtcNow(), ct);
    }

    public async Task DeclineAsync(NetworkCaller caller, Guid requestId, CancellationToken ct)
    {
        var r = await ReceivedAsync(caller, requestId, ct);
        r.Status = RequestStatus.Refusee;
        r.AnsweredAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Ignorer : disparaît de mes invitations ; l'expéditeur n'est pas prévenu (expire au bout de 90 jours).</summary>
    public async Task IgnoreAsync(NetworkCaller caller, Guid requestId, CancellationToken ct)
    {
        var r = await ReceivedAsync(caller, requestId, ct);
        r.Status = RequestStatus.Ignoree;
        r.AnsweredAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    public async Task WithdrawAsync(NetworkCaller caller, Guid requestId, CancellationToken ct)
    {
        var r = await db.Requests.FirstOrDefaultAsync(x => x.Id == requestId && x.SenderId == caller.UserId
            && (x.Status == RequestStatus.EnAttente || x.Status == RequestStatus.Ignoree), ct)
            ?? throw new NetworkException(404, "request_not_found", "Demande introuvable.");
        r.Status = RequestStatus.Retiree;
        r.AnsweredAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
    }

    private async Task<ConnectionRequest> ReceivedAsync(NetworkCaller caller, Guid requestId, CancellationToken ct)
    {
        var expiry = clock.GetUtcNow() - NetworkLimits.RequestLifetime;
        var r = await db.Requests.FirstOrDefaultAsync(x => x.Id == requestId && x.RecipientId == caller.UserId
            && (x.Status == RequestStatus.EnAttente || x.Status == RequestStatus.Ignoree) && x.CreatedAt > expiry, ct);
        if (r is null || await people.IsBlockedEitherWayAsync(r.SenderId, r.RecipientId, ct))
        {
            throw new NetworkException(404, "request_not_found", "Demande introuvable.");
        }

        return r;
    }

    /// <summary>Demande ouverte (en attente ou ignorée) entre deux personnes ; une demande trop ancienne est marquée expirée.</summary>
    private async Task<ConnectionRequest?> OpenRequestAsync(Guid low, Guid high, DateTimeOffset now, CancellationToken ct)
    {
        var open = await db.Requests.FirstOrDefaultAsync(r => r.PairLow == low && r.PairHigh == high
            && (r.Status == RequestStatus.EnAttente || r.Status == RequestStatus.Ignoree), ct);
        if (open is not null && open.CreatedAt <= now - NetworkLimits.RequestLifetime)
        {
            open.Status = RequestStatus.Expiree;
            open.AnsweredAt = now;
            await db.SaveChangesAsync(ct);
            return null;
        }

        return open;
    }

    private async Task AcceptAsync(ConnectionRequest r, DateTimeOffset now, CancellationToken ct)
    {
        r.Status = RequestStatus.Acceptee;
        r.AnsweredAt = now;
        var (low, high) = NetworkRules.Pair(r.SenderId, r.RecipientId);
        if (!await db.Connections.AnyAsync(c => c.UserA == low && c.UserB == high, ct))
        {
            db.Connections.Add(new Connection { UserA = low, UserB = high, CreatedAt = now });
        }

        await db.SaveChangesAsync(ct);
        await notifications.RequestAcceptedAsync(r.RecipientId, r.SenderId, ct);
    }

    private async Task<bool> HasMutualAsync(Guid a, Guid b, CancellationToken ct)
    {
        var mine = await people.ConnectionIdsAsync(a, ct);
        if (mine.Count == 0)
        {
            return false;
        }

        var theirs = await people.ConnectionIdsAsync(b, ct);
        return mine.Overlaps(theirs);
    }

    // ======================= Blocages =======================

    public async Task<IReadOnlyList<PersonCard>> BlockedAsync(NetworkCaller caller, CancellationToken ct)
    {
        var ids = await db.Blocks.AsNoTracking().Where(b => b.BlockerId == caller.UserId).OrderByDescending(b => b.CreatedAt)
            .Select(b => b.BlockedId).ToListAsync(ct);
        var cards = await people.CardsAsync(caller.UserId, ids, ct);
        return ids.Select(id => cards.TryGetValue(id, out var c) ? c : People.Unknown(id)).ToList();
    }

    /// <summary>Bloquer : supprime la connexion et les demandes ouvertes dans les deux sens ; plus aucune demande possible.</summary>
    public async Task BlockAsync(NetworkCaller caller, Guid userId, CancellationToken ct)
    {
        if (userId == caller.UserId)
        {
            throw new NetworkException(400, "self_block", "Tu ne peux pas te bloquer toi-même.");
        }

        var target = await people.UserAsync(userId, ct) ?? throw People.NotFound();
        var now = clock.GetUtcNow();
        if (!await db.Blocks.AnyAsync(b => b.BlockerId == caller.UserId && b.BlockedId == target.Id, ct))
        {
            db.Blocks.Add(new Block { BlockerId = caller.UserId, BlockedId = target.Id, CreatedAt = now });
        }

        var (low, high) = NetworkRules.Pair(caller.UserId, target.Id);
        await db.Connections.Where(c => c.UserA == low && c.UserB == high).ExecuteDeleteAsync(ct);
        await db.Requests.Where(r => r.PairLow == low && r.PairHigh == high && (r.Status == RequestStatus.EnAttente || r.Status == RequestStatus.Ignoree))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, RequestStatus.Retiree).SetProperty(r => r.AnsweredAt, now), ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Double clic : le blocage existe déjà.
        }

        // Les notifications échangées entre les deux comptes disparaissent.
        await notifications.ForgetAsync(caller.UserId, target.Id, ct);
    }

    public async Task UnblockAsync(NetworkCaller caller, Guid userId, CancellationToken ct) =>
        await db.Blocks.Where(b => b.BlockerId == caller.UserId && b.BlockedId == userId).ExecuteDeleteAsync(ct);

    // ======================= Suggestions =======================

    /// <summary>
    /// Personnes que je pourrais connaître : connexions en commun, même classe, même niveau, mêmes clubs.
    /// Jamais un compte bloqué ou qui m'a bloqué, ni un compte caché des recherches, ni une personne déjà connectée ou en demande.
    /// </summary>
    public async Task<IReadOnlyList<SuggestionDto>> SuggestionsAsync(NetworkCaller caller, CancellationToken ct)
    {
        var me = await people.UserAsync(caller.UserId, ct);
        var hidden = await people.HiddenAsync(caller.UserId, ct);
        var mine = await people.ConnectionIdsAsync(caller.UserId, ct);
        var expiry = clock.GetUtcNow() - NetworkLimits.RequestLifetime;
        var pending = await db.Requests.AsNoTracking()
            .Where(r => (r.SenderId == caller.UserId || r.RecipientId == caller.UserId)
                && (r.Status == RequestStatus.EnAttente || r.Status == RequestStatus.Ignoree) && r.CreatedAt > expiry)
            .Select(r => r.SenderId == caller.UserId ? r.RecipientId : r.SenderId).ToListAsync(ct);
        var excluded = new HashSet<Guid>(hidden) { caller.UserId };
        excluded.UnionWith(mine);
        excluded.UnionWith(pending);

        // score : connexions en commun (×3), même classe (×4), même club (×2), même niveau (×1)
        var scores = new Dictionary<Guid, (int Score, int Mutual, string Reason)>();
        void Add(Guid id, int score, string reason, int mutual = 0)
        {
            if (excluded.Contains(id)) return;
            scores.TryGetValue(id, out var cur);
            var best = cur.Reason is null || score > ReasonWeight(cur.Reason, cur.Mutual) ? reason : cur.Reason;
            scores[id] = (cur.Score + score, Math.Max(cur.Mutual, mutual), best);
        }

        if (mine.Count > 0)
        {
            var mineList = mine.ToList();
            var friendsOfFriends = await db.Connections.AsNoTracking()
                .Where(c => mineList.Contains(c.UserA) || mineList.Contains(c.UserB))
                .Select(c => new { c.UserA, c.UserB }).ToListAsync(ct);
            var candidates = friendsOfFriends.Select(c => mine.Contains(c.UserA) && !mine.Contains(c.UserB) ? c.UserB
                : mine.Contains(c.UserB) && !mine.Contains(c.UserA) ? c.UserA : Guid.Empty);
            foreach (var g in candidates.Where(id => id != Guid.Empty).GroupBy(id => id))
            {
                var count = g.Count();
                Add(g.Key, count * 3, count == 1 ? "1 connexion en commun" : $"{count} connexions en commun", count);
            }
        }

        if (me?.GroupId is { } groupId)
        {
            foreach (var u in await people.InGroupsAsync([groupId], 60, ct))
            {
                Add(u.Id, 4, "Même classe");
            }

            if (caller.Program is not null && caller.Level is not null)
            {
                var levelGroups = (await people.SelectableGroupsAsync(ct))
                    .Where(g => g.Program == caller.Program && g.Level == caller.Level && g.Id != groupId).Select(g => g.Id).ToList();
                foreach (var u in await people.InGroupsAsync(levelGroups, 120, ct))
                {
                    Add(u.Id, 1, "Même niveau");
                }
            }
        }

        foreach (var f in await clubs.FellowMembersAsync(caller.UserId, 200, ct))
        {
            Add(f.UserId, 2, $"Club {f.ClubName}");
        }

        if (scores.Count == 0)
        {
            return [];
        }

        var top = scores.OrderByDescending(s => s.Value.Score).Take(NetworkLimits.SuggestionsMax * 2).Select(s => s.Key).ToList();
        var users = await people.UsersAsync(top, ct);
        // « Ne pas apparaître dans les recherches » : jamais suggéré non plus.
        var visible = top.Where(id => users.TryGetValue(id, out var u) && u.IsActive && u.IsVerified && !u.HideFromSearch && u.Role != "Admin")
            .Take(NetworkLimits.SuggestionsMax).ToList();
        var cards = await people.CardsAsync(caller.UserId, visible, ct, hidden);
        return visible.Where(cards.ContainsKey).Select(id => new SuggestionDto(cards[id], scores[id].Reason, scores[id].Mutual)).ToList();
    }

    private static int ReasonWeight(string reason, int mutual) => reason switch
    {
        "Même classe" => 4,
        "Même niveau" => 1,
        _ when reason.StartsWith("Club ", StringComparison.Ordinal) => 2,
        _ => mutual * 3,
    };

    private static IEnumerable<ConnectionDto> Filter(IEnumerable<ConnectionDto> items, string? q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return items;
        }

        var words = q.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return items.Where(c => words.All(w => c.Person.Name.Contains(w, StringComparison.CurrentCultureIgnoreCase)));
    }
}

/// <summary>Refus récent : nouvelle demande possible à partir de <see cref="Until"/>.</summary>
internal sealed class CooldownException(DateTimeOffset until)
    : NetworkException(429, "decline_cooldown", $"Cette personne a refusé ta demande : nouvelle demande possible à partir du {until:dd/MM/yyyy}.")
{
    public DateTimeOffset Until { get; } = until;
}
