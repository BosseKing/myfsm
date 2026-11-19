using System.Security.Claims;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Announcements.Api;

/// <summary>Annonces, commentaires, modération et fil : réservé aux comptes vérifiés (403 sinon).</summary>
internal static class AnnouncementsEndpoints
{
    private const long MaxRequestBytes = 21 * 1024 * 1024;

    public static IEndpointRouteBuilder MapAnnouncementsEndpoints(this IEndpointRouteBuilder app)
    {
        MapAnnouncements(Group(app, "/api/announcements", "Announcements"));
        MapComments(Group(app, "/api/comments", "Comments"));
        MapModeration(Group(app, "/api/moderation", "Moderation"));
        MapFeed(Group(app, "/api/feed", "Feed"));
        MapAdmin(Group(app, "/api/admin", "Announcements"));
        return app;
    }

    private static RouteGroupBuilder Group(IEndpointRouteBuilder app, string prefix, string tag) =>
        app.MapGroup(prefix)
            .WithTags(tag)
            .RequireAuthorization(AuthPolicies.VerifiedUser)
            .AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (AnnouncementException ex)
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
            .ProducesProblem(StatusCodes.Status404NotFound);

    private static void MapAnnouncements(RouteGroupBuilder g)
    {
        g.MapGet("/options", async (ClaimsPrincipal user, AnnouncementService s, CancellationToken ct) =>
                TypedResults.Ok(await s.OptionsAsync(await Caller(user, s, ct), ct)))
            .WithName("GetPublishOptions")
            .WithSummary("Ce que je peux publier : enseignant et admin (toutes les cibles), délégué (cibles qui contiennent sa classe).");

        g.MapGet("/mine", async (ClaimsPrincipal user, AnnouncementService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MineAsync(await Caller(user, s, ct), ct)))
            .WithName("GetMyAnnouncements");

        g.MapGet("/expired", async (ClaimsPrincipal user, AnnouncementService s, CancellationToken ct) =>
                TypedResults.Ok(await s.ExpiredAsync(await Caller(user, s, ct), ct)))
            .WithName("GetExpiredAnnouncements")
            .WithSummary("Annonces expirées qui me concernent (sorties du fil, toujours consultables).");

        g.MapPost("/files", UploadAsync)
            .WithName("UploadAnnouncementFile")
            .WithSummary("Pièce jointe (multipart, champ « file ») : PDF, JPG, PNG, DOCX, PPTX ≤ 20 Mo. Images compressées, sans EXIF.")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .Accepts<IFormFile>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapPost("/", async (ClaimsPrincipal user, AnnouncementService s, AnnouncementRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateAsync(await Caller(user, s, ct), request, ct)))
            .WithName("CreateAnnouncement")
            .WithSummary("Publier. 403 target_not_allowed hors de ses droits ; 409 pin_limit si un délégué a déjà une annonce épinglée.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapGet("/{id:guid}", async (ClaimsPrincipal user, AnnouncementService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(user, s, ct), id, ct)))
            .WithName("GetAnnouncement");

        g.MapPut("/{id:guid}", async (ClaimsPrincipal user, AnnouncementService s, Guid id, AnnouncementRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("UpdateAnnouncement")
            .WithSummary("Modifier (auteur). La version précédente est gardée dans l'historique.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapDelete("/{id:guid}", async (ClaimsPrincipal user, AnnouncementService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteAsync(await Caller(user, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteAnnouncement");

        g.MapPut("/{id:guid}/comments-enabled", async (ClaimsPrincipal user, AnnouncementService s, Guid id, CommentsEnabledRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.SetCommentsEnabledAsync(await Caller(user, s, ct), id, request.Enabled, ct)))
            .WithName("SetAnnouncementCommentsEnabled");

        g.MapGet("/{id:guid}/revisions", async (ClaimsPrincipal user, AnnouncementService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RevisionsAsync(await Caller(user, s, ct), id, ct)))
            .WithName("GetAnnouncementRevisions")
            .WithSummary("Versions précédentes (la plus récente d'abord).");

        g.MapGet("/{id:guid}/files/{fileId:guid}/preview", async (ClaimsPrincipal user, AnnouncementService s, Guid id, Guid fileId, CancellationToken ct) =>
                TypedResults.Ok(await s.FileUrlAsync(await Caller(user, s, ct), id, fileId, download: false, ct)))
            .WithName("GetAnnouncementFilePreviewUrl")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapPost("/{id:guid}/files/{fileId:guid}/download", async (ClaimsPrincipal user, AnnouncementService s, Guid id, Guid fileId, CancellationToken ct) =>
                TypedResults.Ok(await s.FileUrlAsync(await Caller(user, s, ct), id, fileId, download: true, ct)))
            .WithName("GetAnnouncementFileDownloadUrl")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapGet("/{id:guid}/comments", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await comments.ListAsync(await Caller(user, s, ct), id, ct)))
            .WithName("GetComments");

        g.MapPost("/{id:guid}/comments", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, CommentRequest request, CancellationToken ct) =>
                TypedResults.Ok(await comments.CreateAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("CreateComment")
            .WithSummary("Commenter. 409 comments_disabled ; 429 au-delà de 30 commentaires par heure.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        g.MapPost("/{id:guid}/reports", async (ClaimsPrincipal user, AnnouncementService s, Guid id, ContentReportRequest request, CancellationToken ct) =>
            {
                await s.ReportAsync(await Caller(user, s, ct), id, request, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportAnnouncement")
            .WithSummary("Signaler : pas de masquage automatique, l'annonce va dans la file de l'administration.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/{id:guid}/moderation/remove", async (ClaimsPrincipal user, AnnouncementService s, Guid id, ContentModerationRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.RemoveAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("RemoveAnnouncement")
            .WithSummary("Retirer (admin, motif et explication obligatoires, trace).");

        g.MapPost("/{id:guid}/moderation/dismiss", async (ClaimsPrincipal user, AnnouncementService s, Guid id, ContentModerationRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.DismissAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("DismissAnnouncementReports")
            .WithSummary("Classer les signalements sans suite (admin) : l'annonce reste en ligne.");

        g.MapGet("/{id:guid}/moderation/history", async (ClaimsPrincipal user, AnnouncementService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.HistoryAsync(await Caller(user, s, ct), ReportedContent.Annonce, id, ct)))
            .WithName("GetAnnouncementModerationHistory");
    }

    private static void MapComments(RouteGroupBuilder g)
    {
        g.MapDelete("/{id:guid}", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, CancellationToken ct) =>
            {
                await comments.DeleteAsync(await Caller(user, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteComment")
            .WithSummary("Supprimer : auteur du commentaire, ou auteur de l'annonce (tracé).");

        g.MapPost("/{id:guid}/reports", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, ContentReportRequest request, CancellationToken ct) =>
            {
                await comments.ReportAsync(await Caller(user, s, ct), id, request, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportComment")
            .WithSummary("Signaler. Masquage automatique à 3 comptes différents.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/{id:guid}/moderation/remove", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, ContentModerationRequest request, CancellationToken ct) =>
            {
                await comments.RemoveAsync(await Caller(user, s, ct), id, request, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveComment");

        g.MapPost("/{id:guid}/moderation/restore", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, ContentModerationRequest request, CancellationToken ct) =>
            {
                await comments.RestoreAsync(await Caller(user, s, ct), id, request, ct);
                return TypedResults.NoContent();
            })
            .WithName("RestoreComment");

        g.MapGet("/{id:guid}/moderation/history", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await comments.HistoryAsync(await Caller(user, s, ct), id, ct)))
            .WithName("GetCommentModerationHistory");
    }

    private static void MapModeration(RouteGroupBuilder g)
    {
        g.MapGet("/announcements", async (ClaimsPrincipal user, AnnouncementService s, CancellationToken ct) =>
                TypedResults.Ok(await s.ReportedAsync(await Caller(user, s, ct), ct)))
            .WithName("GetReportedAnnouncements")
            .WithSummary("Annonces signalées (admin).");

        g.MapGet("/comments", async (ClaimsPrincipal user, AnnouncementService s, CommentService comments, CancellationToken ct) =>
                TypedResults.Ok(await comments.QueueAsync(await Caller(user, s, ct), ct)))
            .WithName("GetReportedComments")
            .WithSummary("Commentaires masqués ou signalés : délégué (auteurs de sa filière et de son niveau) ou admin.");
    }

    private static void MapAdmin(RouteGroupBuilder g)
    {
        g.MapGet("/stats/announcements", async (ClaimsPrincipal user, AnnouncementService s, CancellationToken ct) =>
                TypedResults.Ok(await s.StatsAsync(await Caller(user, s, ct), ct)))
            .WithName("AdminAnnouncementStats")
            .WithSummary("Chiffres des annonces et des commentaires (tableau de bord).");

        g.MapGet("/announcements", async (ClaimsPrincipal user, AnnouncementService s, AnnouncementStatus? status, AnnouncementCategory? category,
                    bool? expired, string? q, int? page, CancellationToken ct) =>
                TypedResults.Ok(await s.ListAllAsync(await Caller(user, s, ct), status, category, expired, q, page ?? 1, ct)))
            .WithName("AdminListAnnouncements")
            .WithSummary("Toutes les annonces (admin), avec filtres : statut, catégorie, expirées, recherche (titre, auteur).");
    }

    private static void MapFeed(RouteGroupBuilder g)
    {
        g.MapGet("/", async (ClaimsPrincipal user, AnnouncementService s, FeedService feed, FeedFilter? type, AnnouncementCategory? category,
                    DateTimeOffset? cursor, DateTimeOffset? since, CancellationToken ct) =>
                TypedResults.Ok(await feed.GetAsync(await Caller(user, s, ct), type ?? FeedFilter.Tout, category, cursor, since, ct)))
            .WithName("GetFeed")
            .WithSummary("Fil : annonces qui me concernent et ressources de mon niveau, par date. Pagination par curseur.");

        g.MapGet("/unread-count", async (ClaimsPrincipal user, AnnouncementService s, FeedService feed, CancellationToken ct) =>
                TypedResults.Ok(await feed.UnreadCountAsync(await Caller(user, s, ct), ct)))
            .WithName("GetFeedUnreadCount");

        g.MapPost("/seen", async (ClaimsPrincipal user, AnnouncementService s, FeedService feed, CancellationToken ct) =>
                TypedResults.Ok(await feed.MarkSeenAsync(await Caller(user, s, ct), ct)))
            .WithName("MarkFeedSeen")
            .WithSummary("Enregistre ma visite du fil (remet le compteur à zéro).");
    }

    private static async Task<Ok<UploadedAttachmentResponse>> UploadAsync(ClaimsPrincipal user, AnnouncementService s, HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType)
        {
            throw new AnnouncementException(400, "no_file", "Aucun fichier reçu.");
        }

        var form = await request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault()
            ?? throw new AnnouncementException(400, "no_file", "Aucun fichier reçu.");
        if (file.Length > FileLimits.MaxFileBytes)
        {
            throw new AnnouncementException(413, "file_too_large", "Fichier trop lourd : 20 Mo au maximum.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return TypedResults.Ok(await s.UploadAsync(await Caller(user, s, ct), file.FileName, buffer.ToArray(), ct));
    }

    private static Task<Caller> Caller(ClaimsPrincipal user, AnnouncementService s, CancellationToken ct) =>
        s.CallerAsync(
            Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value),
            user.FindFirst(AppClaims.Role)?.Value ?? string.Empty,
            Guid.TryParse(user.FindFirst(AppClaims.GroupId)?.Value, out var g) ? g : null,
            ct);
}
