using System.Security.Claims;
using FsmHub.Modules.Notifications.Application;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Notifications.Api;

/// <summary>Centre de notifications, réglages, sourdines, abonnements push et temps réel. Comptes connectés.</summary>
internal static class NotificationsEndpoints
{
    public static IEndpointRouteBuilder MapNotificationsEndpoints(this IEndpointRouteBuilder app)
    {
        var g = Group(app, "/api/notifications");
        g.MapGet("/", async (ClaimsPrincipal u, NotificationService s, bool? unread, DateTimeOffset? cursor, CancellationToken ct) =>
                TypedResults.Ok(await s.ListAsync(UserId(u), unread ?? false, cursor, ct)))
            .WithName("ListNotifications").WithSummary("Notifications (20 par page) ; contenu devenu inaccessible : « Contenu indisponible ».");
        g.MapGet("/unread-count", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) => TypedResults.Ok(await s.UnreadAsync(UserId(u), ct)))
            .WithName("UnreadNotifications");
        g.MapPost("/{id:guid}/open", async (ClaimsPrincipal u, NotificationService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.OpenAsync(UserId(u), id, ct)))
            .WithName("OpenNotification").WithSummary("Marque comme lue et renvoie le lien (ou « indisponible »).");
        g.MapPost("/read-all", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) =>
            {
                await s.ReadAllAsync(UserId(u), ct);
                return TypedResults.NoContent();
            })
            .WithName("ReadAllNotifications");
        g.MapDelete("/{id:guid}", async (ClaimsPrincipal u, NotificationService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteAsync(UserId(u), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteNotification");
        g.MapGet("/settings", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) => TypedResults.Ok(await s.SettingsAsync(UserId(u), ct)))
            .WithName("NotificationSettings");
        g.MapPut("/settings", async (ClaimsPrincipal u, NotificationService s, SettingsRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SaveSettingsAsync(UserId(u), r, ct)))
            .WithName("SaveNotificationSettings").WithSummary("Par catégorie : dans l'appli / push / désactivé (Compte et Modération : jamais désactivés) ; heures calmes.");
        g.MapGet("/mutes", async (ClaimsPrincipal u, NotificationService s, CancellationToken ct) => TypedResults.Ok(await s.MutesAsync(UserId(u), ct)))
            .WithName("ListMutes");
        g.MapPut("/mutes/{key}", async (ClaimsPrincipal u, NotificationService s, string key, MuteRequest r, CancellationToken ct) =>
            {
                await s.MuteAsync(UserId(u), key, r.Label, ct);
                return TypedResults.NoContent();
            })
            .WithName("Mute").WithSummary("Couper les notifications d'un club, d'un groupe ou d'une publication (club:…, group:…, post:…, cpost:…).");
        g.MapDelete("/mutes/{key}", async (ClaimsPrincipal u, NotificationService s, string key, CancellationToken ct) =>
            {
                await s.UnmuteAsync(UserId(u), key, ct);
                return TypedResults.NoContent();
            })
            .WithName("Unmute");

        var p = Group(app, "/api/push");
        p.MapGet("/key", (IPushSender sender) => TypedResults.Ok(new PushKey(sender.PublicKey)))
            .WithName("PushKey").WithSummary("Clé publique VAPID (null : push non configuré).");
        p.MapGet("/subscriptions", async (ClaimsPrincipal u, NotificationService s, string? current, CancellationToken ct) =>
                TypedResults.Ok(await s.DevicesAsync(UserId(u), current, ct)))
            .WithName("ListPushDevices");
        p.MapPost("/subscriptions", async (ClaimsPrincipal u, NotificationService s, SubscriptionRequest r, CancellationToken ct) =>
            {
                await s.SubscribeAsync(UserId(u), r, ct);
                return TypedResults.NoContent();
            })
            .WithName("SubscribePush");
        p.MapPost("/subscriptions/remove", async (ClaimsPrincipal u, NotificationService s, UnsubscribeRequest r, CancellationToken ct) =>
            {
                await s.UnsubscribeAsync(UserId(u), r.Endpoint, ct);
                return TypedResults.NoContent();
            })
            .WithName("UnsubscribePush").WithSummary("Désabonne cet appareil (adresse dans le corps).");
        p.MapDelete("/subscriptions/{id:guid}", async (ClaimsPrincipal u, NotificationService s, Guid id, CancellationToken ct) =>
            {
                await s.RemoveDeviceAsync(UserId(u), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemovePushDevice");

        app.MapHub<NotificationsHub>("/hubs/notifications", o => o.CloseOnAuthenticationExpiration = true);
        return app;
    }

    private static RouteGroupBuilder Group(IEndpointRouteBuilder app, string prefix) =>
        app.MapGroup(prefix).WithTags("Notifications")
            .RequireAuthorization(AuthPolicies.Authenticated)
            .AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (NotificationException ex)
                {
                    return TypedResults.Problem(title: ex.Code, detail: ex.Message, statusCode: ex.Status,
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Code });
                }
            })
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value);
}
