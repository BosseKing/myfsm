using System.Text.RegularExpressions;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Notifications.Application;

internal sealed class NotificationException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>
/// Centre de notifications : liste (texte composé à l'affichage), lu / non lu, ouverture. Le contenu source est vérifié
/// à chaque affichage par son module : supprimé, masqué ou inaccessible → « Contenu indisponible », sans texte ni lien.
/// Une notification dont tous les acteurs sont bloqués (dans un sens ou l'autre) n'est pas affichée.
/// </summary>
internal sealed partial class NotificationService(
    INotificationsDb db,
    IUserDirectory users,
    IBlockList blocks,
    IProfileDirectory profiles,
    IEnumerable<INotificationSourceProvider> providers,
    IPushSender sender,
    TimeProvider clock)
{
    private const int PageSize = 20;

    public async Task<NotificationPage> ListAsync(Guid viewerId, bool unreadOnly, DateTimeOffset? cursor, CancellationToken ct)
    {
        var query = Visible(viewerId);
        if (unreadOnly)
        {
            query = query.Where(n => n.ReadAt == null);
        }

        if (cursor is { } before)
        {
            var b = before.ToUniversalTime();
            query = query.Where(n => n.UpdatedAt < b);
        }

        var rows = await query.OrderByDescending(n => n.UpdatedAt).Take(PageSize).ToListAsync(ct);
        var items = await DtosAsync(viewerId, rows, ct);
        return new NotificationPage(items, rows.Count == PageSize ? rows[^1].UpdatedAt : null);
    }

    public async Task<UnreadCount> UnreadAsync(Guid viewerId, CancellationToken ct) =>
        new(await Visible(viewerId).CountAsync(n => n.ReadAt == null, ct));

    /// <summary>Clic : marque comme lue et renvoie le lien, ou « indisponible » si le contenu ne l'est plus.</summary>
    public async Task<OpenResult> OpenAsync(Guid viewerId, Guid id, CancellationToken ct)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.RecipientId == viewerId, ct)
            ?? throw new NotificationException(404, "notification_not_found", "Notification introuvable.");
        n.ReadAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        var dto = (await DtosAsync(viewerId, [n], ct)).FirstOrDefault();
        return dto is null || dto.Unavailable ? new OpenResult(null, true) : new OpenResult(dto.Url, false);
    }

    public async Task ReadAllAsync(Guid viewerId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await db.Notifications.Where(n => n.RecipientId == viewerId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }

    public async Task DeleteAsync(Guid viewerId, Guid id, CancellationToken ct) =>
        await db.Notifications.Where(n => n.Id == id && n.RecipientId == viewerId).ExecuteDeleteAsync(ct);

    /// <summary>Conservées 90 jours.</summary>
    private IQueryable<Notification> Visible(Guid viewerId)
    {
        var since = clock.GetUtcNow() - NotificationRules.Retention;
        return db.Notifications.AsNoTracking().Where(n => n.RecipientId == viewerId && n.UpdatedAt > since);
    }

    internal async Task<List<NotificationDto>> DtosAsync(Guid viewerId, IReadOnlyList<Notification> rows, CancellationToken ct)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var hidden = await blocks.HiddenForAsync(viewerId, ct);
        var actorIds = rows.SelectMany(r => r.ActorIds).Distinct().ToList();
        var people = await users.FindManyAsync(actorIds, ct);
        var cards = await profiles.CardsAsync(viewerId, actorIds, ct);
        var accessible = await AccessibleAsync(viewerId, rows, ct);

        var result = new List<NotificationDto>(rows.Count);
        foreach (var n in rows)
        {
            var visibleActors = n.ActorIds.Where(id => !hidden.Contains(id) && people.TryGetValue(id, out var u) && u.IsActive).ToList();
            if (n.ActorIds.Count > 0 && visibleActors.Count == 0)
            {
                continue; // acteurs bloqués ou suspendus : la notification disparaît
            }

            var unavailable = n.SourceModule is not null && !accessible.Contains(Key(n.SourceModule, n.SourceType!, n.SourceId!));
            var names = visibleActors.Select(id => $"{people[id].FirstName} {people[id].LastName}".Trim()).ToList();
            var actor = visibleActors.Count > 0
                ? new NotificationActor(visibleActors[0], names[0], cards.TryGetValue(visibleActors[0], out var card) ? card.AvatarUrl : null)
                : null;
            result.Add(new NotificationDto(n.Id, n.Kind, n.Category,
                unavailable ? "Contenu indisponible" : NotificationTexts.Compose(n.Kind, names, Math.Max(n.ActorCount - (n.ActorIds.Count - visibleActors.Count), visibleActors.Count), n.EventCount, n.Params),
                unavailable ? null : n.Url, unavailable, n.ReadAt is not null, n.UpdatedAt, unavailable ? null : actor, n.ActorCount));
        }

        return result;
    }

    /// <summary>Sources encore accessibles, demandées à chaque module (par lots).</summary>
    internal async Task<HashSet<string>> AccessibleAsync(Guid viewerId, IReadOnlyList<Notification> rows, CancellationToken ct)
    {
        var result = new HashSet<string>();
        foreach (var group in rows.Where(r => r.SourceModule is not null).GroupBy(r => r.SourceModule!))
        {
            var provider = providers.FirstOrDefault(p => p.Module == group.Key);
            if (provider is null)
            {
                continue; // module inconnu : contenu considéré indisponible
            }

            var sources = group.Select(r => new NotificationSource(r.SourceModule!, r.SourceType!, r.SourceId!)).Distinct().ToList();
            foreach (var id in await provider.AccessibleAsync(viewerId, sources, ct))
            {
                foreach (var s in sources.Where(s => s.Id == id))
                {
                    result.Add(Key(s.Module, s.Type, s.Id));
                }
            }
        }

        return result;
    }

    private static string Key(string module, string type, string id) => $"{module}|{type}|{id}";

    // ======================= Réglages =======================

    public async Task<SettingsDto> SettingsAsync(Guid userId, CancellationToken ct)
    {
        var s = await db.Settings.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        return ToDto(s);
    }

    public async Task<SettingsDto> SaveSettingsAsync(Guid userId, SettingsRequest request, CancellationToken ct)
    {
        if (!TimeOnly.TryParse(request.QuietStart, out var start) || !TimeOnly.TryParse(request.QuietEnd, out var end))
        {
            throw new NotificationException(400, "invalid_quiet_hours", "Heures calmes invalides (format HH:mm).");
        }

        var s = await db.Settings.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (s is null)
        {
            s = new NotificationSettings { UserId = userId };
            db.Settings.Add(s);
        }

        s.Modes = Enum.GetValues<NotificationCategory>().ToDictionary(c => c.ToString(), c =>
        {
            var mode = request.Modes.TryGetValue(c, out var m) ? m : NotificationRules.ModeOf(s, c);
            return (mode == DeliveryMode.Desactive && !NotificationRules.CanDisable(c) ? DeliveryMode.Appli : mode).ToString();
        });
        s.QuietEnabled = request.QuietEnabled;
        s.QuietStart = start;
        s.QuietEnd = end;
        s.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return ToDto(s);
    }

    private SettingsDto ToDto(NotificationSettings? s) => new(
        Enum.GetValues<NotificationCategory>().Select(c => new CategorySetting(c, NotificationRules.ModeOf(s, c), NotificationRules.CanDisable(c))).ToList(),
        s?.QuietEnabled ?? true,
        (s?.QuietStart ?? NotificationRules.DefaultQuietStart).ToString("HH:mm"),
        (s?.QuietEnd ?? NotificationRules.DefaultQuietEnd).ToString("HH:mm"),
        sender.Available);

    // ======================= Sourdines =======================

    [GeneratedRegex(@"^(club|group|post|cpost):[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$")]
    private static partial Regex MuteKey();

    public async Task<IReadOnlyList<MuteDto>> MutesAsync(Guid userId, CancellationToken ct) =>
        await db.Mutes.AsNoTracking().Where(m => m.UserId == userId).OrderByDescending(m => m.CreatedAt)
            .Select(m => new MuteDto(m.Key, m.Label, m.CreatedAt)).ToListAsync(ct);

    public async Task MuteAsync(Guid userId, string key, string label, CancellationToken ct)
    {
        if (!MuteKey().IsMatch(key))
        {
            throw new NotificationException(400, "invalid_mute", "Sourdine invalide.");
        }

        if (!await db.Mutes.AnyAsync(m => m.UserId == userId && m.Key == key, ct))
        {
            db.Mutes.Add(new Mute { UserId = userId, Key = key, Label = label.Trim(), CreatedAt = clock.GetUtcNow() });
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // double clic
            }
        }
    }

    public async Task UnmuteAsync(Guid userId, string key, CancellationToken ct) =>
        await db.Mutes.Where(m => m.UserId == userId && m.Key == key).ExecuteDeleteAsync(ct);

    // ======================= Appareils (push) =======================

    public async Task SubscribeAsync(Guid userId, SubscriptionRequest request, CancellationToken ct)
    {
        if (!Uri.TryCreate(request.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new NotificationException(400, "invalid_endpoint", "Abonnement push invalide.");
        }

        var existing = await db.Subscriptions.FirstOrDefaultAsync(s => s.Endpoint == request.Endpoint, ct);
        if (existing is null)
        {
            db.Subscriptions.Add(new PushSubscription
            {
                Id = Guid.CreateVersion7(clock.GetUtcNow()), UserId = userId, Endpoint = request.Endpoint, P256dh = request.P256dh,
                Auth = request.Auth, Label = request.Label, CreatedAt = clock.GetUtcNow(),
            });
        }
        else
        {
            // Même appareil, autre compte (ordinateur partagé) : l'abonnement passe au compte connecté.
            existing.UserId = userId;
            existing.P256dh = request.P256dh;
            existing.Auth = request.Auth;
            existing.Label = request.Label;
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task UnsubscribeAsync(Guid userId, string endpoint, CancellationToken ct) =>
        await db.Subscriptions.Where(s => s.UserId == userId && s.Endpoint == endpoint).ExecuteDeleteAsync(ct);

    public async Task RemoveDeviceAsync(Guid userId, Guid id, CancellationToken ct) =>
        await db.Subscriptions.Where(s => s.UserId == userId && s.Id == id).ExecuteDeleteAsync(ct);

    public async Task<IReadOnlyList<DeviceDto>> DevicesAsync(Guid userId, string? currentEndpoint, CancellationToken ct) =>
        (await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId).OrderByDescending(s => s.CreatedAt).ToListAsync(ct))
        .Select(s => new DeviceDto(s.Id, s.Label, s.CreatedAt, s.LastSuccessAt, s.Endpoint == currentEndpoint)).ToList();
}
