using System.Security.Claims;
using System.Text.RegularExpressions;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Domain;
using FsmHub.Modules.Network.Infrastructure;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Network.Api;

/// <summary>
/// Réseau : profils, connexions, blocages, publications personnelles, modération. Comptes vérifiés uniquement ;
/// droits, blocages et réglages relus en base à chaque requête.
/// </summary>
internal static partial class NetworkEndpoints
{
    private const long ImageRequestBytes = 21 * 1024 * 1024;

    public static IEndpointRouteBuilder MapNetworkEndpoints(this IEndpointRouteBuilder app)
    {
        MapProfiles(Group(app, "/api/profiles", "Profiles"), Group(app, "/api/me/profile", "Profiles"));
        MapConnections(Group(app, "/api/connections", "Connections"), Group(app, "/api/blocks", "Connections"));
        MapPosts(Group(app, "/api/network", "Network"));
        MapModeration(Group(app, "/api", "Network", AuthPolicies.Admin));
        MapMedia(app);
        return app;
    }

    private static RouteGroupBuilder Group(IEndpointRouteBuilder app, string prefix, string tag, string policy = AuthPolicies.VerifiedUser) =>
        app.MapGroup(prefix)
            .WithTags(tag)
            .RequireAuthorization(policy)
            .AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (CooldownException ex)
                {
                    return TypedResults.Problem(title: ex.Code, detail: ex.Message, statusCode: ex.Status,
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Code, ["until"] = ex.Until });
                }
                catch (NetworkException ex)
                {
                    return TypedResults.Problem(title: ex.Code, detail: ex.Message, statusCode: ex.Status,
                        extensions: new Dictionary<string, object?> { ["code"] = ex.Code });
                }
                catch (UnreadableFileException ex)
                {
                    return TypedResults.Problem(title: "unreadable_image", detail: ex.Message, statusCode: StatusCodes.Status415UnsupportedMediaType,
                        extensions: new Dictionary<string, object?> { ["code"] = "unreadable_image" });
                }
            })
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

    // ======================= Profils =======================

    private static void MapProfiles(RouteGroupBuilder g, RouteGroupBuilder me)
    {
        g.MapGet("/{handle}", async (ClaimsPrincipal u, People p, ProfileService s, string handle, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(u, p, ct), handle, ct)))
            .WithName("GetProfile")
            .WithSummary("Profil public : relation, « Se connecter » possible ou non, connexions (selon le réglage), en commun, clubs, compteurs. 404 si bloqué ou suspendu.");
        g.MapGet("/{handle}/posts", async (ClaimsPrincipal u, People p, NetworkPostService s, string handle, DateTimeOffset? cursor, CancellationToken ct) =>
                TypedResults.Ok(await s.ByAuthorAsync(await Caller(u, p, ct), handle, cursor, ct)))
            .WithName("GetProfilePosts");
        g.MapGet("/{handle}/resources", async (ClaimsPrincipal u, People p, ProfileService s, string handle, CancellationToken ct) =>
                TypedResults.Ok(await s.ResourcesAsync(await Caller(u, p, ct), handle, ct)))
            .WithName("GetProfileResources").WithSummary("Ressources partagées sous son nom (jamais les dépôts anonymes).");
        g.MapGet("/{handle}/connections", async (ClaimsPrincipal u, People p, ProfileService s, string handle, CancellationToken ct) =>
                TypedResults.Ok(await s.ConnectionsAsync(await Caller(u, p, ct), handle, ct)))
            .WithName("GetProfileConnections").WithSummary("Connexions du profil, selon son réglage (403 connections_hidden).");
        g.MapPost("/{handle}/reports", async (ClaimsPrincipal u, People p, ProfileService s, string handle, ProfileReportRequest r, CancellationToken ct) =>
            {
                await s.ReportAsync(await Caller(u, p, ct), handle, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportProfile").WithSummary("Signaler un profil, sa photo ou sa bannière (file de l'administration).");

        me.MapGet("/", async (ClaimsPrincipal u, People p, ProfileService s, CancellationToken ct) => TypedResults.Ok(await s.MineAsync(await Caller(u, p, ct), ct)))
            .WithName("GetMyProfile");
        me.MapPut("/", async (ClaimsPrincipal u, People p, ProfileService s, ProfileRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(u, p, ct), r, ct)))
            .WithName("UpdateMyProfile").WithSummary("Bio (300), compétences (15 au plus), liens https (LinkedIn et GitHub sur leur domaine).");
        me.MapPut("/privacy", async (ClaimsPrincipal u, People p, ProfileService s, PrivacyRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SetPrivacyAsync(await Caller(u, p, ct), r, ct)))
            .WithName("SetMyPrivacy").WithSummary("Qui peut m'envoyer une demande ; qui voit mes connexions. Appliqué aussitôt.");
        me.MapPost("/avatar", async (ClaimsPrincipal u, People p, ProfileService s, HttpRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.SetAvatarAsync(await Caller(u, p, ct), await ReadFileAsync(request, ct), ct)))
            .WithName("SetMyAvatar").WithSummary("Photo déjà recadrée en carré (JPG, PNG) : WebP 96 et 400 px, sans EXIF.")
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ImageRequestBytes)).Accepts<IFormFile>("multipart/form-data");
        me.MapDelete("/avatar", async (ClaimsPrincipal u, People p, ProfileService s, CancellationToken ct) =>
                TypedResults.Ok(await s.RemovePictureAsync(await Caller(u, p, ct), banner: false, ct)))
            .WithName("RemoveMyAvatar");
        me.MapPost("/banner", async (ClaimsPrincipal u, People p, ProfileService s, HttpRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.SetBannerAsync(await Caller(u, p, ct), await ReadFileAsync(request, ct), ct)))
            .WithName("SetMyBanner").WithSummary("Bannière déjà recadrée au format 3:1 : WebP 600×200 et 1 500×500.")
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ImageRequestBytes)).Accepts<IFormFile>("multipart/form-data");
        me.MapDelete("/banner", async (ClaimsPrincipal u, People p, ProfileService s, CancellationToken ct) =>
                TypedResults.Ok(await s.RemovePictureAsync(await Caller(u, p, ct), banner: true, ct)))
            .WithName("RemoveMyBanner");
    }

    // ======================= Connexions et blocages =======================

    private static void MapConnections(RouteGroupBuilder g, RouteGroupBuilder blocks)
    {
        g.MapGet("/", async (ClaimsPrincipal u, People p, RelationService s, string? q, CancellationToken ct) =>
                TypedResults.Ok(await s.ConnectionsAsync(await Caller(u, p, ct), q, ct)))
            .WithName("ListConnections");
        g.MapGet("/summary", async (ClaimsPrincipal u, People p, RelationService s, CancellationToken ct) =>
                TypedResults.Ok(await s.SummaryAsync(await Caller(u, p, ct), ct)))
            .WithName("GetNetworkSummary").WithSummary("Invitations reçues en attente et nombre de connexions (onglet Réseau).");
        g.MapDelete("/{userId:guid}", async (ClaimsPrincipal u, People p, RelationService s, Guid userId, CancellationToken ct) =>
            {
                await s.RemoveConnectionAsync(await Caller(u, p, ct), userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveConnection");
        g.MapGet("/suggestions", async (ClaimsPrincipal u, People p, RelationService s, CancellationToken ct) =>
                TypedResults.Ok(await s.SuggestionsAsync(await Caller(u, p, ct), ct)))
            .WithName("ConnectionSuggestions").WithSummary("Même classe, même niveau, mêmes clubs, connexions en commun ; jamais un compte bloqué ou caché des recherches.");
        g.MapGet("/requests", async (ClaimsPrincipal u, People p, RelationService s, RequestDirection? direction, CancellationToken ct) =>
                TypedResults.Ok(await s.RequestsAsync(await Caller(u, p, ct), direction ?? RequestDirection.Recues, ct)))
            .WithName("ListConnectionRequests");
        g.MapPost("/requests", async (ClaimsPrincipal u, People p, RelationService s, SendRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SendAsync(await Caller(u, p, ct), r, ct)))
            .WithName("SendConnectionRequest")
            .WithSummary("Demande avec petit mot (200). Demande croisée : connexion directe. 429 : 50 par jour, 300 en attente, 30 jours après un refus.");
        g.MapPost("/requests/{id:guid}/accept", async (ClaimsPrincipal u, People p, RelationService s, Guid id, CancellationToken ct) =>
            {
                await s.AcceptAsync(await Caller(u, p, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("AcceptConnectionRequest");
        g.MapPost("/requests/{id:guid}/decline", async (ClaimsPrincipal u, People p, RelationService s, Guid id, CancellationToken ct) =>
            {
                await s.DeclineAsync(await Caller(u, p, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeclineConnectionRequest").WithSummary("Refuser : nouvelle demande de cette personne possible après 30 jours.");
        g.MapPost("/requests/{id:guid}/ignore", async (ClaimsPrincipal u, People p, RelationService s, Guid id, CancellationToken ct) =>
            {
                await s.IgnoreAsync(await Caller(u, p, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("IgnoreConnectionRequest").WithSummary("Ignorer : disparaît de mes invitations, l'expéditeur n'est pas prévenu.");
        g.MapDelete("/requests/{id:guid}", async (ClaimsPrincipal u, People p, RelationService s, Guid id, CancellationToken ct) =>
            {
                await s.WithdrawAsync(await Caller(u, p, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("WithdrawConnectionRequest");

        blocks.MapGet("/", async (ClaimsPrincipal u, People p, RelationService s, CancellationToken ct) =>
                TypedResults.Ok(await s.BlockedAsync(await Caller(u, p, ct), ct)))
            .WithName("ListBlocks");
        blocks.MapPut("/{userId:guid}", async (ClaimsPrincipal u, People p, RelationService s, Guid userId, CancellationToken ct) =>
            {
                await s.BlockAsync(await Caller(u, p, ct), userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("BlockUser").WithSummary("Masque le profil, les publications et les commentaires dans les deux sens ; supprime la connexion.");
        blocks.MapDelete("/{userId:guid}", async (ClaimsPrincipal u, People p, RelationService s, Guid userId, CancellationToken ct) =>
            {
                await s.UnblockAsync(await Caller(u, p, ct), userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("UnblockUser");
    }

    // ======================= Publications =======================

    private static void MapPosts(RouteGroupBuilder g)
    {
        g.MapPost("/posts/images", async (ClaimsPrincipal u, People p, NetworkPostService s, HttpRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.UploadImageAsync(await Caller(u, p, ct), await ReadFileAsync(request, ct), ct)))
            .WithName("UploadNetworkImage").WithSummary("Image d'une publication (JPG, PNG) : WebP 640 et 1 280 px, sans EXIF.")
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ImageRequestBytes)).Accepts<IFormFile>("multipart/form-data");
        g.MapPost("/posts", async (ClaimsPrincipal u, People p, NetworkPostService s, NetworkPostRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateAsync(await Caller(u, p, ct), r, ct)))
            .WithName("CreateNetworkPost")
            .WithSummary("429 : 10 publications par heure ; 3 par jour pour un compte vérifié depuis moins de 24 h. 403 posting_suspended.");
        g.MapGet("/posts/{id:guid}", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(u, p, ct), id, ct)))
            .WithName("GetNetworkPost");
        g.MapPut("/posts/{id:guid}", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, NetworkPostRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(u, p, ct), id, r, ct)))
            .WithName("UpdateNetworkPost").WithSummary("Modifier (mention « modifiée »).");
        g.MapDelete("/posts/{id:guid}", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteAsync(await Caller(u, p, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteNetworkPost");
        g.MapPut("/posts/{id:guid}/comments-enabled", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, NetworkCommentsEnabledRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SetCommentsEnabledAsync(await Caller(u, p, ct), id, r.Enabled, ct)))
            .WithName("SetNetworkPostComments");
        g.MapPut("/posts/{id:guid}/like", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.LikeAsync(await Caller(u, p, ct), id, true, ct)))
            .WithName("LikeNetworkPost");
        g.MapDelete("/posts/{id:guid}/like", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.LikeAsync(await Caller(u, p, ct), id, false, ct)))
            .WithName("UnlikeNetworkPost");
        g.MapGet("/posts/{id:guid}/likes", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.LikesAsync(await Caller(u, p, ct), id, ct)))
            .WithName("ListNetworkPostLikes");
        g.MapGet("/posts/{id:guid}/comments", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.CommentsAsync(await Caller(u, p, ct), id, ct)))
            .WithName("ListNetworkComments");
        g.MapPost("/posts/{id:guid}/comments", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, NetworkCommentRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CommentAsync(await Caller(u, p, ct), id, r, ct)))
            .WithName("CommentNetworkPost").WithSummary("Réponse : ParentId (un seul niveau). 429 : 30 commentaires par heure.");
        g.MapPost("/posts/{id:guid}/reports", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, NetworkReportRequest r, CancellationToken ct) =>
            {
                await s.ReportPostAsync(await Caller(u, p, ct), id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportNetworkPost").WithSummary("Masquée automatiquement à 3 signalements de comptes différents.");
        g.MapDelete("/comments/{id:guid}", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteCommentAsync(await Caller(u, p, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteNetworkComment");
        g.MapPost("/comments/{id:guid}/reports", async (ClaimsPrincipal u, People p, NetworkPostService s, Guid id, NetworkReportRequest r, CancellationToken ct) =>
            {
                await s.ReportCommentAsync(await Caller(u, p, ct), id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportNetworkComment");
    }

    // ======================= Modération (administration) =======================

    private static void MapModeration(RouteGroupBuilder g)
    {
        g.MapGet("/moderation/network", async (ClaimsPrincipal u, People p, NetworkModerationService s, CancellationToken ct) =>
                TypedResults.Ok(await s.QueueAsync(await Caller(u, p, ct), ct)))
            .WithName("NetworkModerationQueue").WithSummary("Publications, commentaires, profils, photos et bannières signalés.");
        g.MapGet("/moderation/network/log", async (ClaimsPrincipal u, People p, NetworkModerationService s, CancellationToken ct) =>
                TypedResults.Ok(await s.LogAsync(await Caller(u, p, ct), ct)))
            .WithName("NetworkModerationLog");
        g.MapPost("/moderation/network/{type}/{id:guid}/remove", async (ClaimsPrincipal u, People p, NetworkModerationService s,
                NetworkReportTarget type, Guid id, ModerationDecision r, CancellationToken ct) =>
            {
                await s.RemoveAsync(await Caller(u, p, ct), type, id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("NetworkModerationRemove").WithSummary("Retirer (photo ou bannière supprimée ; profil : bio, compétences et liens effacés). Tracé.");
        g.MapPost("/moderation/network/{type}/{id:guid}/restore", async (ClaimsPrincipal u, People p, NetworkModerationService s,
                NetworkReportTarget type, Guid id, ModerationDecision r, CancellationToken ct) =>
            {
                await s.RestoreAsync(await Caller(u, p, ct), type, id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("NetworkModerationRestore").WithSummary("Remettre un contenu masqué, ou classer les signalements sans suite. Tracé.");
        g.MapGet("/admin/network/suspensions", async (ClaimsPrincipal u, People p, NetworkModerationService s, CancellationToken ct) =>
                TypedResults.Ok(await s.SuspensionsAsync(await Caller(u, p, ct), ct)))
            .WithName("ListPostingSuspensions");
        g.MapPost("/admin/users/{userId:guid}/posting-suspension", async (ClaimsPrincipal u, People p, NetworkModerationService s,
                Guid userId, PostingSuspensionRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SuspendAsync(await Caller(u, p, ct), userId, r, ct)))
            .WithName("SuspendPosting").WithSummary("Suspendre la publication jusqu'à une date (lecture conservée), avec motif. Tracé.");
        g.MapDelete("/admin/users/{userId:guid}/posting-suspension", async (ClaimsPrincipal u, People p, NetworkModerationService s, Guid userId, CancellationToken ct) =>
            {
                await s.LiftAsync(await Caller(u, p, ct), userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("LiftPostingSuspension");
    }

    // ======================= Médias (cookie) =======================

    [GeneratedRegex(@"^(avatars|banners)/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/\d{1,19}/(96|400|600|1500)\.webp$|^posts/[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/(640|1280)\.webp$")]
    private static partial Regex MediaPath();

    private static void MapMedia(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/media/session", (HttpContext http, ClaimsPrincipal u, MediaTokens tokens) =>
            {
                http.Response.Cookies.Append(MediaTokens.CookieName, tokens.Issue(UserId(u)), new CookieOptions
                {
                    HttpOnly = true,
                    Secure = tokens.Secure,
                    SameSite = SameSiteMode.Strict,
                    Path = "/media",
                    Domain = tokens.Domain,
                    MaxAge = MediaTokens.Lifetime,
                });
                return TypedResults.NoContent();
            })
            .WithTags("Network").RequireAuthorization(AuthPolicies.Authenticated)
            .WithName("OpenMediaSession")
            .WithSummary("Pose le cookie média (24 h, HttpOnly, limité à /media) : photos et images servies sans lien signé, en cache navigateur.");

        // Hors OpenAPI : servi directement au navigateur (<img src="/media/…">).
        app.MapGet("/media/{**path}", async (HttpContext http, string path, MediaTokens tokens, IFileStorage storage, ILoggerFactory logs, CancellationToken ct) =>
            {
                if (!tokens.Validate(http.Request.Cookies[MediaTokens.CookieName]))
                {
                    return Results.StatusCode(StatusCodes.Status401Unauthorized);
                }

                if (!MediaPath().IsMatch(path))
                {
                    return Results.NotFound();
                }

                try
                {
                    var stream = await storage.OpenReadAsync(MediaPaths.Key(path), ct);
                    // Adresse versionnée : le navigateur garde le fichier un an sans redemander (privé : pas de cache partagé).
                    http.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
                    http.Response.Headers.XContentTypeOptions = "nosniff";
                    return Results.Stream(stream, "image/webp");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logs.CreateLogger("Media").LogDebug(ex, "Fichier média introuvable : {Path}", path);
                    return Results.NotFound();
                }
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
    }

    private static async Task<byte[]> ReadFileAsync(HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType) throw new NetworkException(400, "no_file", "Aucun fichier reçu.");
        var form = await request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault() ?? throw new NetworkException(400, "no_file", "Aucun fichier reçu.");
        if (file.Length > ImageRequestBytes) throw new NetworkException(413, "file_too_large", "Fichier trop lourd.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }

    private static Guid UserId(ClaimsPrincipal user) => Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value);

    private static Task<NetworkCaller> Caller(ClaimsPrincipal user, People people, CancellationToken ct) => people.CallerAsync(UserId(user), ct);
}
