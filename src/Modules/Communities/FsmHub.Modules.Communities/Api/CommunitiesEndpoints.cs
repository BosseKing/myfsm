using System.Security.Claims;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Communities.Api;

/// <summary>Clubs, groupes, publications : comptes vérifiés uniquement. Les droits sont relus en base à chaque requête.</summary>
internal static class CommunitiesEndpoints
{
    private const long ImageRequestBytes = 21 * 1024 * 1024;

    /// <summary>Vidéo : 200 Mo + marge pour l'enveloppe multipart (nginx autorise 210 Mo sur cette route seulement).</summary>
    private const long VideoRequestBytes = 210L * 1024 * 1024;

    public static IEndpointRouteBuilder MapCommunitiesEndpoints(this IEndpointRouteBuilder app)
    {
        var g = Group(app, "/api/communities", "Communities");
        MapCommunities(g);
        MapPeople(g);
        MapPosts(Group(app, "/api/posts", "Posts"), g);
        MapComments(Group(app, "/api/post-comments", "Posts"));
        MapModeration(Group(app, "/api", "Communities"));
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
                catch (CommunityException ex)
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
            .ProducesProblem(StatusCodes.Status409Conflict);

    private static void MapCommunities(RouteGroupBuilder g)
    {
        g.MapGet("/clubs", async (ClaimsPrincipal u, CommunityService s, string? q, ClubCategory? category, int? page, CancellationToken ct) =>
                TypedResults.Ok(await s.ClubsAsync(await Caller(u, s, ct), q, category, page ?? 1, ct)))
            .WithName("ListClubs").WithSummary("Annuaire des clubs validés : recherche (nom, description) et catégorie.");
        g.MapGet("/clubs/mine", async (ClaimsPrincipal u, CommunityService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MineAsync(await Caller(u, s, ct), CommunityKind.Club, ct)))
            .WithName("MyClubs").WithSummary("Clubs suivis, dont je suis membre ou dans l'équipe, et mes demandes en attente.");
        g.MapGet("/clubs/requests", async (ClaimsPrincipal u, CommunityService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MyClubRequestsAsync(await Caller(u, s, ct), ct)))
            .WithName("MyClubRequests");
        g.MapPost("/clubs", async (ClaimsPrincipal u, CommunityService s, CommunityRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.RequestClubAsync(await Caller(u, s, ct), r, ct)))
            .WithName("RequestClub").WithSummary("Demande de création de club (validée ou refusée par l'administration). 409 name_taken.");
        g.MapGet("/clubs/by-slug/{slug}", async (ClaimsPrincipal u, CommunityService s, string slug, CancellationToken ct) =>
            {
                var caller = await Caller(u, s, ct);
                return TypedResults.Ok(await s.GetAsync(caller, await s.ResolveSlugAsync(CommunityKind.Club, slug, ct), ct));
            })
            .WithName("GetClubBySlug");

        g.MapGet("/groups", async (ClaimsPrincipal u, CommunityService s, string? q, CancellationToken ct) =>
                TypedResults.Ok(await s.SearchGroupsAsync(await Caller(u, s, ct), q, ct)))
            .WithName("SearchGroups").WithSummary("Groupes visibles (les groupes secrets n'apparaissent jamais).");
        g.MapGet("/groups/mine", async (ClaimsPrincipal u, CommunityService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MineAsync(await Caller(u, s, ct), CommunityKind.Groupe, ct)))
            .WithName("MyGroups");
        g.MapPost("/groups", async (ClaimsPrincipal u, CommunityService s, CommunityRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateGroupAsync(await Caller(u, s, ct), r, ct)))
            .WithName("CreateGroup").WithSummary("Créer un groupe (10 au plus par compte). 409 group_limit.");
        g.MapGet("/groups/by-slug/{slug}", async (ClaimsPrincipal u, CommunityService s, string slug, CancellationToken ct) =>
            {
                var caller = await Caller(u, s, ct);
                return TypedResults.Ok(await s.GetAsync(caller, await s.ResolveSlugAsync(CommunityKind.Groupe, slug, ct), ct));
            })
            .WithName("GetGroupBySlug");

        g.MapGet("/invitations", async (ClaimsPrincipal u, CommunityService s, CancellationToken ct) =>
                TypedResults.Ok(await s.InvitationsAsync(await Caller(u, s, ct), ct)))
            .WithName("MyGroupInvitations");

        g.MapPost("/images", async (ClaimsPrincipal u, CommunityService s, PostService posts, HttpRequest request, CancellationToken ct) =>
            {
                var (bytes, _) = await ReadFileAsync(request, ImageRequestBytes, ct);
                return TypedResults.Ok(await posts.UploadImageAsync(await Caller(u, s, ct), null, MediaKind.Logo, bytes, ct));
            })
            .WithName("UploadCommunityLogo").WithSummary("Logo d'un club ou image d'un groupe (JPG, PNG ≤ 20 Mo, champ « file »).")
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ImageRequestBytes)).Accepts<IFormFile>("multipart/form-data");

        g.MapGet("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(u, s, ct), id, ct)))
            .WithName("GetCommunity");
        g.MapPut("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, Guid id, CommunityRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(u, s, ct), id, r, ct)))
            .WithName("UpdateCommunity");
        g.MapDelete("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteAsync(await Caller(u, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteCommunity").WithSummary("Suppression logique (responsable / créateur) ; fichiers effacés ensuite.");
        g.MapPut("/{id:guid}/follow", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.FollowAsync(await Caller(u, s, ct), id, true, ct)))
            .WithName("FollowClub");
        g.MapDelete("/{id:guid}/follow", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.FollowAsync(await Caller(u, s, ct), id, false, ct)))
            .WithName("UnfollowClub");
        g.MapGet("/{id:guid}/history", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.HistoryAsync(await Caller(u, s, ct), id, ct)))
            .WithName("GetCommunityHistory").WithSummary("Trace des actions (administrateurs de la communauté, administration).");
    }

    private static void MapPeople(RouteGroupBuilder g)
    {
        g.MapPost("/{id:guid}/membership", async (ClaimsPrincipal u, CommunityService s, Guid id, MembershipRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.DeclareMembershipAsync(await Caller(u, s, ct), id, r, ct)))
            .WithName("DeclareClubMembership").WithSummary("Club : « Je suis membre » (poste facultatif), à confirmer par un administrateur.");
        g.MapDelete("/{id:guid}/membership", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
            {
                await s.CancelRequestAsync(await Caller(u, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("CancelMembershipRequest");
        g.MapPost("/{id:guid}/join", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RequestJoinAsync(await Caller(u, s, ct), id, ct)))
            .WithName("RequestToJoinGroup").WithSummary("Groupe visible : demander à rejoindre (409 rejoin_blocked pendant 30 jours après un retrait).");
        g.MapPost("/{id:guid}/invitations", async (ClaimsPrincipal u, CommunityService s, Guid id, InviteRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.InviteAsync(await Caller(u, s, ct), id, r, ct)))
            .WithName("InviteToGroup").WithSummary("Inviter (administrateurs du groupe), 50 invitations par jour. Idempotent.")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        g.MapPost("/{id:guid}/invitation/accept", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RespondToInvitationAsync(await Caller(u, s, ct), id, true, ct)))
            .WithName("AcceptGroupInvitation");
        g.MapPost("/{id:guid}/invitation/decline", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RespondToInvitationAsync(await Caller(u, s, ct), id, false, ct)))
            .WithName("DeclineGroupInvitation");
        g.MapPost("/{id:guid}/invitation/ignore", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
            {
                await s.IgnoreInvitationsAsync(await Caller(u, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("IgnoreGroupInvitations").WithSummary("Ignorer définitivement les invitations de ce groupe.");
        g.MapGet("/{id:guid}/people", async (ClaimsPrincipal u, CommunityService s, Guid id, Membership? status, CancellationToken ct) =>
                TypedResults.Ok(await s.PeopleAsync(await Caller(u, s, ct), id, status, ct)))
            .WithName("ListCommunityPeople").WithSummary("Membres confirmés ; demandes / déclarations / invitations pour les administrateurs.");
        g.MapPost("/{id:guid}/people/{userId:guid}/confirm", async (ClaimsPrincipal u, CommunityService s, Guid id, Guid userId, CancellationToken ct) =>
            {
                await s.ConfirmAsync(await Caller(u, s, ct), id, userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("ConfirmMember");
        g.MapPost("/{id:guid}/people/{userId:guid}/refuse", async (ClaimsPrincipal u, CommunityService s, Guid id, Guid userId, CancellationToken ct) =>
            {
                await s.RefuseAsync(await Caller(u, s, ct), id, userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("RefuseMember");
        g.MapPost("/{id:guid}/people/{userId:guid}/remove", async (ClaimsPrincipal u, CommunityService s, Guid id, Guid userId, CancellationToken ct) =>
            {
                await s.RemoveMemberAsync(await Caller(u, s, ct), id, userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveMember");
        g.MapPut("/{id:guid}/people/{userId:guid}/role", async (ClaimsPrincipal u, CommunityService s, Guid id, Guid userId, RoleRequest r, CancellationToken ct) =>
            {
                await s.SetRoleAsync(await Caller(u, s, ct), id, userId, r.Role, ct);
                return TypedResults.NoContent();
            })
            .WithName("SetMemberRole");
        g.MapPost("/{id:guid}/transfer", async (ClaimsPrincipal u, CommunityService s, Guid id, TransferRequest r, CancellationToken ct) =>
            {
                await s.TransferAsync(await Caller(u, s, ct), id, r.UserId, ct);
                return TypedResults.NoContent();
            })
            .WithName("TransferOwnership").WithSummary("Passation du rôle de responsable / créateur à un membre confirmé.");
        g.MapPost("/{id:guid}/leave", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
            {
                await s.LeaveAsync(await Caller(u, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("LeaveCommunity").WithSummary("Quitter. 409 must_transfer pour le responsable et le dernier administrateur.");
    }

    private static void MapPosts(RouteGroupBuilder posts, RouteGroupBuilder communities)
    {
        communities.MapGet("/{id:guid}/posts", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, DateTimeOffset? cursor, CancellationToken ct) =>
                TypedResults.Ok(await p.ListAsync(await Caller(u, s, ct), id, cursor, ct)))
            .WithName("ListCommunityPosts");
        communities.MapPost("/{id:guid}/posts", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, PostRequest r, CancellationToken ct) =>
                TypedResults.Ok(await p.CreateAsync(await Caller(u, s, ct), id, r, ct)))
            .WithName("CreatePost").WithSummary("Publier : texte, 10 images, lien YouTube / Facebook, vidéo envoyée (clubs), événement (clubs).")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        posts.MapPost("/images", async (ClaimsPrincipal u, CommunityService s, PostService p, HttpRequest request, CancellationToken ct) =>
            {
                var (bytes, form) = await ReadFileAsync(request, ImageRequestBytes, ct);
                return TypedResults.Ok(await p.UploadImageAsync(await Caller(u, s, ct), CommunityId(form), MediaKind.Image, bytes, ct));
            })
            .WithName("UploadPostImage").WithSummary("Image d'une publication (multipart : communityId + file). JPG, PNG ≤ 20 Mo, sans EXIF.")
            .DisableAntiforgery().WithMetadata(new RequestSizeLimitAttribute(ImageRequestBytes)).Accepts<IFormFile>("multipart/form-data");

        posts.MapPost("/videos", async (ClaimsPrincipal u, CommunityService s, PostService p, IVideoTranscoder transcoder, HttpRequest request, CancellationToken ct) =>
            {
                if (!request.HasFormContentType) throw new CommunityException(400, "no_file", "Aucun fichier reçu.");
                var form = await request.ReadFormAsync(ct);
                var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault() ?? throw new CommunityException(400, "no_file", "Aucun fichier reçu.");
                var temp = Path.Combine(Path.GetTempPath(), "myfsm-upload-" + Guid.NewGuid().ToString("N"));
                try
                {
                    await using (var target = File.Create(temp))
                    {
                        await file.CopyToAsync(target, ct);
                    }

                    return TypedResults.Ok(await p.UploadVideoAsync(await Caller(u, s, ct), CommunityId(form) ?? Guid.Empty, temp, file.Length, file.FileName, transcoder, ct));
                }
                finally
                {
                    File.Delete(temp);
                }
            })
            .WithName("UploadPostVideo").WithSummary("Vidéo (clubs validés) : 2 min et 200 Mo au plus, recompressée en arrière-plan (multipart : communityId + file).")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(VideoRequestBytes))
            .WithFormOptions(multipartBodyLengthLimit: VideoRequestBytes)
            .Accepts<IFormFile>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType);

        posts.MapGet("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await p.GetAsync(await Caller(u, s, ct), id, ct)))
            .WithName("GetPost");
        posts.MapPut("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, PostRequest r, CancellationToken ct) =>
                TypedResults.Ok(await p.UpdateAsync(await Caller(u, s, ct), id, r, ct)))
            .WithName("UpdatePost");
        posts.MapDelete("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
            {
                await p.DeleteAsync(await Caller(u, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeletePost");
        posts.MapPut("/{id:guid}/interest", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await p.SetInterestAsync(await Caller(u, s, ct), id, true, ct)))
            .WithName("MarkInterested").WithSummary("« Ça m'intéresse » sur un événement (idempotent).");
        posts.MapDelete("/{id:guid}/interest", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await p.SetInterestAsync(await Caller(u, s, ct), id, false, ct)))
            .WithName("UnmarkInterested");
        posts.MapGet("/{id:guid}/comments", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await p.CommentsAsync(await Caller(u, s, ct), id, ct)))
            .WithName("ListPostComments");
        posts.MapPost("/{id:guid}/comments", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, PostCommentRequest r, CancellationToken ct) =>
                TypedResults.Ok(await p.CommentAsync(await Caller(u, s, ct), id, r, ct)))
            .WithName("CreatePostComment").ProducesProblem(StatusCodes.Status429TooManyRequests);
        posts.MapPost("/{id:guid}/reports", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CommunityReportRequest r, CancellationToken ct) =>
            {
                await p.ReportAsync(await Caller(u, s, ct), ReportTarget.Publication, id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportPost").WithSummary("Signaler une publication (masquée à 3 signalements).");
    }

    private static void MapComments(RouteGroupBuilder g)
    {
        g.MapDelete("/{id:guid}", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
            {
                await p.DeleteCommentAsync(await Caller(u, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeletePostComment");
        g.MapPost("/{id:guid}/reports", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CommunityReportRequest r, CancellationToken ct) =>
            {
                await p.ReportAsync(await Caller(u, s, ct), ReportTarget.Commentaire, id, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportPostComment");
    }

    private static void MapModeration(RouteGroupBuilder g)
    {
        g.MapGet("/communities/{id:guid}/moderation", async (ClaimsPrincipal u, CommunityService s, PostService p, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await p.CommunityQueueAsync(await Caller(u, s, ct), id, ct)))
            .WithName("GetCommunityModerationQueue").WithSummary("Contenus signalés : groupe (publications et commentaires), club (commentaires).");
        g.MapPost("/community-moderation/{type}/{targetId:guid}/escalate", async (ClaimsPrincipal u, CommunityService s, PostService p, ReportTarget type, Guid targetId, CancellationToken ct) =>
            {
                await p.EscalateAsync(await Caller(u, s, ct), type, targetId, ct);
                return TypedResults.NoContent();
            })
            .WithName("EscalateReport").WithSummary("Groupe : transmettre à l'administration (automatique après 72 h).");
        g.MapPost("/community-moderation/{type}/{targetId:guid}/remove", async (ClaimsPrincipal u, CommunityService s, PostService p, ReportTarget type, Guid targetId, CommunityModerationRequest r, CancellationToken ct) =>
            {
                await p.ModerateAsync(await Caller(u, s, ct), type, targetId, remove: true, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveCommunityContent");
        g.MapPost("/community-moderation/{type}/{targetId:guid}/restore", async (ClaimsPrincipal u, CommunityService s, PostService p, ReportTarget type, Guid targetId, CommunityModerationRequest r, CancellationToken ct) =>
            {
                await p.ModerateAsync(await Caller(u, s, ct), type, targetId, remove: false, r, ct);
                return TypedResults.NoContent();
            })
            .WithName("RestoreCommunityContent");
        g.MapGet("/moderation/communities", async (ClaimsPrincipal u, CommunityService s, PostService p, CancellationToken ct) =>
                TypedResults.Ok(await p.PlatformQueueAsync(await Caller(u, s, ct), ct)))
            .WithName("GetPlatformCommunityQueue").WithSummary("Administration : publications de club signalées, contenus de groupe transmis.");

        g.MapGet("/users/search", async (ClaimsPrincipal u, CommunityService s, string? q, CancellationToken ct) =>
                TypedResults.Ok(await s.SearchUsersAsync(await Caller(u, s, ct), q, ct)))
            .WithName("SearchUsers").WithSummary("Comptes vérifiés (3 caractères minimum, 10 résultats, 30 recherches par heure). Jamais d'e-mail.")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        g.MapGet("/me/clubs", async (ClaimsPrincipal u, CommunityService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MyClubsAsync(await Caller(u, s, ct), ct)))
            .WithName("MyConfirmedClubs").WithSummary("Participations confirmées à des clubs (profil).");

        var admin = g.MapGroup("/admin/communities");
        admin.MapGet("/", async (ClaimsPrincipal u, CommunityService s, CommunityStatus? status, CommunityKind? kind, string? q, CancellationToken ct) =>
                TypedResults.Ok(await s.AdminListAsync(await Caller(u, s, ct), status, kind, q, ct)))
            .WithName("AdminListCommunities");
        admin.MapPost("/{id:guid}/approve", async (ClaimsPrincipal u, CommunityService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.ApproveAsync(await Caller(u, s, ct), id, ct)))
            .WithName("AdminApproveClub");
        admin.MapPost("/{id:guid}/reject", async (ClaimsPrincipal u, CommunityService s, Guid id, DecisionRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.RejectAsync(await Caller(u, s, ct), id, r.Reason, ct)))
            .WithName("AdminRejectClub");
        admin.MapPost("/{id:guid}/suspend", async (ClaimsPrincipal u, CommunityService s, Guid id, DecisionRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SuspendAsync(await Caller(u, s, ct), id, r.Reason, suspend: true, ct)))
            .WithName("AdminSuspendCommunity");
        admin.MapPost("/{id:guid}/restore", async (ClaimsPrincipal u, CommunityService s, Guid id, DecisionRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SuspendAsync(await Caller(u, s, ct), id, r.Reason, suspend: false, ct)))
            .WithName("AdminRestoreCommunity");
        admin.MapPost("/{id:guid}/owner", async (ClaimsPrincipal u, CommunityService s, Guid id, OwnerRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ReassignOwnerAsync(await Caller(u, s, ct), id, r.UserId, r.Reason, ct)))
            .WithName("AdminReassignOwner").WithSummary("Réattribuer le rôle de responsable à un membre confirmé (responsable parti ou inactif), avec trace.");
    }

    private static async Task<(byte[] Bytes, IFormCollection Form)> ReadFileAsync(HttpRequest request, long max, CancellationToken ct)
    {
        if (!request.HasFormContentType) throw new CommunityException(400, "no_file", "Aucun fichier reçu.");
        var form = await request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault() ?? throw new CommunityException(400, "no_file", "Aucun fichier reçu.");
        if (file.Length > max) throw new CommunityException(413, "file_too_large", "Fichier trop lourd.");
        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        return (buffer.ToArray(), form);
    }

    private static Guid? CommunityId(IFormCollection form) => Guid.TryParse(form["communityId"], out var id) ? id : null;

    private static Task<CommunityCaller> Caller(ClaimsPrincipal user, CommunityService s, CancellationToken ct) =>
        s.CallerAsync(Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value), ct);
}

/// <summary>Réattribution du rôle de responsable par l'administration (motif obligatoire).</summary>
public sealed record OwnerRequest(Guid UserId, string? Reason);
