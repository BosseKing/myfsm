using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Notifications.Application;

/// <summary>Message envoyé au service push (texte déjà neutre pour un groupe secret).</summary>
internal sealed record PushMessage(string Title, string Body, string Url, string Tag);

internal enum PushOutcome
{
    Sent,

    /// <summary>Abonnement expiré ou révoqué (404 / 410) : à supprimer.</summary>
    Gone,

    Failed,
}

/// <summary>Envoi Web Push (VAPID). Available : faux sans clés configurées (cloche seulement).</summary>
internal interface IPushSender
{
    bool Available { get; }

    string? PublicKey { get; }

    Task<PushOutcome> SendAsync(PushSubscription subscription, PushMessage message, CancellationToken cancellationToken);
}

/// <summary>Temps réel : prévenir les comptes que leurs notifications ont changé (la cloche se met à jour).</summary>
internal interface IRealtimeNotifier
{
    Task ChangedAsync(IReadOnlyCollection<Guid> userIds);
}

/// <summary>Réveille le traitement de la file dès qu'un événement arrive (sinon il vérifie toutes les 2 s).</summary>
internal sealed class JobSignal
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Notify()
    {
        if (_signal.CurrentCount == 0)
        {
            try { _signal.Release(); } catch (SemaphoreFullException) { }
        }
    }

    public Task<bool> WaitAsync(TimeSpan timeout, CancellationToken ct) => _signal.WaitAsync(timeout, ct);
}

/// <summary>
/// Mise en file des événements. Ne lève jamais : base indisponible ou événement invalide → erreur journalisée,
/// l'action d'origine réussit quand même.
/// </summary>
internal sealed partial class Notifier(INotificationsDb db, JobSignal signal, TimeProvider clock, ILogger<Notifier> logger) : INotifier
{
    public async Task PublishAsync(NotificationEvent notification, CancellationToken cancellationToken = default)
    {
        try
        {
            var now = clock.GetUtcNow();
            db.Jobs.Add(NewJob(notification, null, now, now));
            await db.SaveChangesAsync(CancellationToken.None);
            signal.Notify();
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            LogPublishFailed(ex, notification.Kind);
        }
    }

    public async Task ScheduleAsync(string key, DateTimeOffset at, NotificationEvent notification, CancellationToken cancellationToken = default)
    {
        try
        {
            var now = clock.GetUtcNow();
            var job = await db.Jobs.FirstOrDefaultAsync(j => j.ScheduleKey == key && j.Status == JobStatus.EnAttente, CancellationToken.None);
            if (job is null)
            {
                await db.Jobs.Where(j => j.ScheduleKey == key).ExecuteDeleteAsync(CancellationToken.None); // ancien rappel déjà envoyé
                db.Jobs.Add(NewJob(notification, key, at, now));
            }
            else
            {
                job.EventJson = EventJson.Serialize(notification);
                job.NotBefore = at;
                job.UpdatedAt = now;
            }

            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            LogPublishFailed(ex, notification.Kind);
        }
    }

    public async Task CancelAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await db.Jobs.Where(j => j.ScheduleKey == key && j.Status == JobStatus.EnAttente).ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogPublishFailed(ex, NotificationKind.EventReminder);
        }
    }

    public async Task ForgetBetweenAsync(Guid userA, Guid userB, CancellationToken cancellationToken = default)
    {
        try
        {
            await db.Notifications
                .Where(n => (n.RecipientId == userA && n.ActorIds.Contains(userB)) || (n.RecipientId == userB && n.ActorIds.Contains(userA)))
                .ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogPublishFailed(ex, NotificationKind.ConnectionRequest);
        }
    }

    private static NotificationJob NewJob(NotificationEvent e, string? key, DateTimeOffset notBefore, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        EventJson = EventJson.Serialize(e),
        ScheduleKey = key,
        NotBefore = notBefore,
        Status = JobStatus.EnAttente,
        CreatedAt = now,
        UpdatedAt = now,
    };

    [LoggerMessage(Level = LogLevel.Error, Message = "Notification « {Kind} » non mise en file (l'action d'origine a réussi).")]
    private partial void LogPublishFailed(Exception ex, NotificationKind kind);
}

/// <summary>Destinataires d'une audience, par identifiant croissant (reprise possible au milieu d'un événement).</summary>
internal sealed class AudienceResolver(IUserDirectory users, IEnumerable<ICommunityAudience> communities, IEnumerable<ICourseAudience> courses)
{
    public async Task<IReadOnlyList<Guid>> PageAsync(Audience audience, Guid? after, int take, CancellationToken ct)
    {
        switch (audience.Kind)
        {
            case AudienceKind.Users:
                return audience.Ids.Distinct().Order().Where(id => after is null || id.CompareTo(after.Value) > 0).Take(take).ToList();
            case AudienceKind.Classes:
                return await users.PageMemberIdsAsync(audience.Ids, includeTeachers: false, after, take, ct);
            case AudienceKind.AllMembers:
                return await users.PageMemberIdsAsync(null, includeTeachers: true, after, take, ct);
            case AudienceKind.Moderators:
                return (await users.ModeratorIdsAsync(audience.Program, audience.Level, ct))
                    .Order().Where(id => after is null || id.CompareTo(after.Value) > 0).Take(take).ToList();
            case AudienceKind.CourseStudents or AudienceKind.AssignmentPending:
                var course = courses.FirstOrDefault();
                return course is null ? [] : await course.PageAsync(audience.Kind, audience.Ids[0], after, take, ct);
            default:
                var provider = communities.FirstOrDefault();
                return provider is null ? [] : await provider.PageAsync(audience.Kind, audience.Ids[0], after, take, ct);
        }
    }
}

/// <summary>
/// Distribution d'un événement, lot par lot : destinataires filtrés (soi-même, blocages, sourdines, catégorie
/// désactivée), notification créée ou mise à jour (regroupement), avancement enregistré dans la même transaction.
/// Idempotence : une notification garde l'identifiant du dernier événement appliqué ; un lot rejoué après un
/// redémarrage ne crée ni notification ni push en double.
/// </summary>
internal sealed partial class Dispatcher(
    INotificationsDb db,
    AudienceResolver audiences,
    IBlockList blocks,
    IUserDirectory users,
    PushService push,
    IRealtimeNotifier realtime,
    IOptions<NotificationOptions> options,
    TimeProvider clock,
    ILogger<Dispatcher> logger)
{
    /// <summary>Traite l'événement ; <paramref name="maxBatches"/> : interruption simulée (tests).</summary>
    public async Task ProcessAsync(NotificationJob job, int maxBatches, CancellationToken ct)
    {
        var e = EventJson.Deserialize(job.EventJson);
        var category = NotificationRules.CategoryOf(e.Kind, e.Important);
        var hiddenForActor = e.ActorId is { } actor ? await blocks.HiddenForAsync(actor, ct) : new HashSet<Guid>();
        var muteKeys = e.MuteKeys ?? [];
        var parameters = new Dictionary<string, string>(e.Params ?? new Dictionary<string, string>());
        if (e.Important)
        {
            parameters["important"] = "1";
        }

        // Nom de l'acteur pour le texte du push (l'affichage, lui, relit les noms à jour).
        if (e.ActorId is { } actorId && await users.FindAsync(actorId, ct) is { } actorAccount)
        {
            parameters["actor"] = $"{actorAccount.FirstName} {actorAccount.LastName}".Trim();
        }

        for (var batch = 0; batch < maxBatches; batch++)
        {
            var ids = await audiences.PageAsync(e.Audience, job.Cursor, options.Value.BatchSize, ct);
            if (ids.Count == 0)
            {
                job.Status = JobStatus.Termine;
                job.LockedUntil = null;
                job.UpdatedAt = clock.GetUtcNow();
                await db.SaveChangesAsync(ct);
                return;
            }

            // Jamais pour sa propre action, ni entre comptes bloqués.
            var candidates = ids.Where(id => id != e.ActorId && !hiddenForActor.Contains(id)).ToList();
            var muted = muteKeys.Count == 0 ? [] : (await db.Mutes.AsNoTracking()
                .Where(m => candidates.Contains(m.UserId) && muteKeys.Contains(m.Key)).Select(m => m.UserId).ToListAsync(ct)).ToHashSet();
            var settings = await db.Settings.AsNoTracking().Where(s => candidates.Contains(s.UserId)).ToDictionaryAsync(s => s.UserId, ct);
            var recipients = candidates.Where(id => !muted.Contains(id)
                && NotificationRules.ModeOf(settings.GetValueOrDefault(id), category) != DeliveryMode.Desactive).ToList();
            var existing = await db.Notifications.Where(n => recipients.Contains(n.RecipientId) && n.GroupKey == e.GroupKey)
                .ToDictionaryAsync(n => n.RecipientId, ct);

            var now = clock.GetUtcNow();
            var changed = new List<Notification>();
            foreach (var recipient in recipients)
            {
                if (existing.TryGetValue(recipient, out var n))
                {
                    if (n.LastJobId == job.Id)
                    {
                        continue; // déjà appliqué avant l'interruption
                    }

                    if (n.ReadAt is not null && NotificationRules.ResetOnRead(e.Kind))
                    {
                        n.ActorIds = [];
                        n.ActorCount = 0;
                        n.EventCount = 0;
                    }
                }
                else
                {
                    n = new Notification { Id = Guid.CreateVersion7(now), RecipientId = recipient, GroupKey = e.GroupKey, CreatedAt = now };
                    db.Notifications.Add(n);
                }

                Apply(n, e, category, parameters, now, job.Id);
                changed.Add(n);
            }

            job.Cursor = ids[^1];
            job.Delivered += changed.Count;
            job.UpdatedAt = now;
            job.LockedUntil = now.AddMinutes(5);
            await db.SaveChangesAsync(ct); // notifications et avancement ensemble

            // Après l'enregistrement : jamais deux fois (au pire, un push perdu si le serveur s'arrête ici).
            if (changed.Count > 0)
            {
                await SafeAsync(() => realtime.ChangedAsync(changed.Select(c => c.RecipientId).ToList()));
                await SafeAsync(() => push.DeliverAsync(changed, settings, ct));
            }
        }
    }

    private static void Apply(Notification n, NotificationEvent e, NotificationCategory category, Dictionary<string, string> parameters, DateTimeOffset now, Guid jobId)
    {
        n.Kind = e.Kind;
        n.Category = category;
        n.SourceModule = e.Source?.Module;
        n.SourceType = e.Source?.Type;
        n.SourceId = e.Source?.Id;
        n.Url = e.Url;
        n.Params = parameters;
        n.Secret = e.Secret;
        n.Important = e.Important;
        if (e.ActorId is { } actor)
        {
            if (e.ActorTotal is null && !n.ActorIds.Contains(actor))
            {
                n.ActorCount++;
            }

            n.ActorIds = [actor, .. n.ActorIds.Where(id => id != actor).Take(NotificationRules.MaxActors - 1)];
        }

        // Compteur recalculé depuis la source (nombre réel de J'aime), jamais incrémenté : retirer puis remettre
        // son J'aime ne compte pas deux fois.
        if (e.ActorTotal is { } total)
        {
            n.ActorCount = Math.Max(total, 1);
        }

        n.EventCount++;
        n.ReadAt = null;
        n.UpdatedAt = now;
        n.LastJobId = jobId;
    }

    private async Task SafeAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            LogSideEffectFailed(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Push ou temps réel indisponible : notifications enregistrées, envoi abandonné.")]
    private partial void LogSideEffectFailed(Exception ex);
}

/// <summary>
/// Push : catégorie en mode Push, appareil abonné, hors heures calmes (annonce importante : envoyée à leur fin si
/// toujours visible), 10 par heure et par compte au plus (le reste attend dans la cloche). Abonnements invalides supprimés.
/// </summary>
internal sealed partial class PushService(
    INotificationsDb db,
    IPushSender sender,
    IHourlyQuota quota,
    TimeProvider clock,
    ILogger<PushService> logger)
{
    public async Task DeliverAsync(IReadOnlyList<Notification> notifications, IReadOnlyDictionary<Guid, NotificationSettings> settings, CancellationToken ct)
    {
        if (!sender.Available)
        {
            return;
        }

        var wanted = notifications.Where(n => NotificationRules.ModeOf(settings.GetValueOrDefault(n.RecipientId), n.Category) == DeliveryMode.Push).ToList();
        if (wanted.Count == 0)
        {
            return;
        }

        var userIds = wanted.Select(n => n.RecipientId).Distinct().ToList();
        var subscriptions = (await db.Subscriptions.Where(s => userIds.Contains(s.UserId)).ToListAsync(ct)).GroupBy(s => s.UserId).ToDictionary(g => g.Key, g => g.ToList());
        var now = clock.GetUtcNow();
        foreach (var n in wanted.Where(n => subscriptions.ContainsKey(n.RecipientId)))
        {
            var userSettings = settings.GetValueOrDefault(n.RecipientId);
            if (NotificationRules.IsQuiet(userSettings, now))
            {
                if (NotificationRules.DeferredAfterQuietHours(n.Kind, n.Important))
                {
                    await db.DeferredPushes.Where(d => d.NotificationId == n.Id).ExecuteDeleteAsync(ct);
                    db.DeferredPushes.Add(new DeferredPush { NotificationId = n.Id, RecipientId = n.RecipientId, DueAt = NotificationRules.QuietEndAfter(userSettings, now) });
                    await db.SaveChangesAsync(ct);
                }

                continue;
            }

            await SendAsync(n, subscriptions[n.RecipientId], ct);
        }
    }

    /// <summary>Envoie (plafond horaire compris) ; utilisé aussi pour les push reportés après les heures calmes.</summary>
    public async Task SendAsync(Notification n, IReadOnlyList<PushSubscription> subscriptions, CancellationToken ct)
    {
        if (!await quota.TryAcquireAsync("push", n.RecipientId, NotificationRules.PushPerHour))
        {
            return; // plafond atteint : la notification reste dans la cloche
        }

        var names = n.Params.TryGetValue("actor", out var actorName) ? new[] { actorName } : [];
        var text = NotificationTexts.Compose(n.Kind, names, n.ActorCount, n.EventCount, n.Params);

        var (title, body) = NotificationTexts.Push(n.Kind, text, n.Secret);
        var message = new PushMessage(title, body, $"/notifications/{n.Id}", n.GroupKey);
        foreach (var subscription in subscriptions)
        {
            var outcome = await sender.SendAsync(subscription, message, ct);
            if (outcome == PushOutcome.Gone)
            {
                await db.Subscriptions.Where(s => s.Id == subscription.Id).ExecuteDeleteAsync(ct);
                LogGone(subscription.UserId);
            }
            else if (outcome == PushOutcome.Sent)
            {
                await db.Subscriptions.Where(s => s.Id == subscription.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.LastSuccessAt, clock.GetUtcNow()), ct);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Abonnement push expiré supprimé (compte {UserId}).")]
    private partial void LogGone(Guid userId);
}
