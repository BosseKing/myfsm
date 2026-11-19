using System.Security.Claims;
using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Resources.Api;

/// <summary>Ressources partagées : réservé aux comptes vérifiés (403 sinon, le front invite à se vérifier).</summary>
internal static class ResourcesEndpoints
{
    /// <summary>Un envoi : un fichier de 20 Mo, ou des photos (compressées côté navigateur) jusqu'à 21 Mo au total.</summary>
    private const long MaxRequestBytes = 21 * 1024 * 1024;

    public static IEndpointRouteBuilder MapResourcesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/resources")
            .WithTags("Resources")
            .RequireAuthorization(AuthPolicies.VerifiedUser)
            .AddEndpointFilter(async (context, next) =>
            {
                try
                {
                    return await next(context);
                }
                catch (ResourceException ex)
                {
                    var extensions = new Dictionary<string, object?>(ex.Extensions) { ["code"] = ex.Code };
                    return TypedResults.Problem(title: ex.Code, detail: ex.Message, statusCode: ex.Status, extensions: extensions);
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

        group.MapGet("/catalog", async (ClaimsPrincipal user, ResourceService s, string? program, int? level, CancellationToken ct) =>
                TypedResults.Ok(await s.CatalogAsync(await Caller(user, s, ct), program, level, ct)))
            .WithName("GetResourceCatalog")
            .WithSummary("Matières d'une filière et d'un niveau (par défaut ceux de ma classe), avec le nombre de ressources.");

        group.MapGet("/", async (ClaimsPrincipal user, ResourceService s, string? program, int? level, string? subject,
                    ResourceType? type, string? q, string? sort, int? page, CancellationToken ct) =>
                TypedResults.Ok(await s.SearchAsync(await Caller(user, s, ct), new ResourceQuery(program, level, subject, type, q, sort, page ?? 1), ct)))
            .WithName("SearchResources")
            .WithSummary("Liste ou recherche plein texte (titre, description, matière). sort : recent (défaut) ou downloads.");

        group.MapGet("/mine", async (ClaimsPrincipal user, ResourceService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MineAsync(await Caller(user, s, ct), ct)))
            .WithName("GetMyResources")
            .WithSummary("Mes dépôts (visibles, masqués ou retirés).");

        group.MapGet("/quota", async (ClaimsPrincipal user, ResourceService s, CancellationToken ct) =>
                TypedResults.Ok(await s.QuotaAsync(await Caller(user, s, ct), ct)))
            .WithName("GetResourceQuota")
            .WithSummary("Dépôts du jour / limite (20 par jour).");

        group.MapGet("/moderation", async (ClaimsPrincipal user, ResourceService s, CancellationToken ct) =>
                TypedResults.Ok(await s.ModerationQueueAsync(await Caller(user, s, ct), ct)))
            .WithName("GetModerationQueue")
            .WithSummary("Ressources masquées ou signalées : délégué (sa filière et son niveau) ou admin (tout).");

        group.MapGet("/{id:guid}", async (ClaimsPrincipal user, ResourceService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(user, s, ct), id, ct)))
            .WithName("GetResource");

        group.MapGet("/{id:guid}/preview", async (ClaimsPrincipal user, ResourceService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.FileUrlAsync(await Caller(user, s, ct), id, download: false, ct)))
            .WithName("GetResourcePreviewUrl")
            .WithSummary("URL signée (5 min) pour l'aperçu d'un PDF ou d'une image. 429 au-delà de 100 demandes par heure.")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/{id:guid}/download", async (ClaimsPrincipal user, ResourceService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.FileUrlAsync(await Caller(user, s, ct), id, download: true, ct)))
            .WithName("GetResourceDownloadUrl")
            .WithSummary("URL signée (5 min) de téléchargement ; compte le téléchargement. 429 au-delà de 100 demandes par heure.")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/files", UploadAsync)
            .WithName("UploadResourceFile")
            .WithSummary("Étape 1 du dépôt (multipart, champ « files ») : un fichier (PDF, JPG, PNG, DOCX, PPTX ≤ 20 Mo) ou "
                + "jusqu'à 20 photos assemblées en un PDF. Renvoie les ressources déjà publiées avec le même fichier.")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .Accepts<IFormFileCollection>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/", async (ClaimsPrincipal user, ResourceService s, CreateResourceRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateAsync(await Caller(user, s, ct), request, ct)))
            .WithName("CreateResource")
            .WithSummary("Étape 2 du dépôt : publie la ressource. 409 duplicate_resource si le fichier est déjà dans cette matière.")
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPut("/{id:guid}", async (ClaimsPrincipal user, ResourceService s, Guid id, UpdateResourceRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("UpdateResource");

        group.MapDelete("/{id:guid}", async (ClaimsPrincipal user, ResourceService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteAsync(await Caller(user, s, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteResource");

        group.MapPost("/{id:guid}/reports", async (ClaimsPrincipal user, ResourceService s, Guid id, ReportRequest request, CancellationToken ct) =>
            {
                await s.ReportAsync(await Caller(user, s, ct), id, request, ct);
                return TypedResults.NoContent();
            })
            .WithName("ReportResource")
            .WithSummary("Signaler (un signalement actif par compte). Masquage automatique à 3 comptes différents.")
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/moderation/remove", async (ClaimsPrincipal user, ResourceService s, Guid id, ModerationRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.RemoveAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("RemoveResource")
            .WithSummary("Retirer (motif et explication). Motif ContenuProtege : le fichier ne pourra plus être redéposé.");

        group.MapPost("/{id:guid}/moderation/restore", async (ClaimsPrincipal user, ResourceService s, Guid id, ModerationRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.RestoreAsync(await Caller(user, s, ct), id, request, ct)))
            .WithName("RestoreResource")
            .WithSummary("Remettre en ligne une ressource masquée ou signalée (les signalements sont effacés).");

        group.MapGet("/{id:guid}/moderation/history", async (ClaimsPrincipal user, ResourceService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.HistoryAsync(await Caller(user, s, ct), id, ct)))
            .WithName("GetResourceModerationHistory");

        app.MapGet("/api/admin/stats/resources", async (ResourceService s, CancellationToken ct) => TypedResults.Ok(await s.StatsAsync(ct)))
            .WithTags("Resources")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithName("AdminResourceStats")
            .WithSummary("Chiffres des ressources (tableau de bord) : en ligne, signalées, par filière, les plus téléchargées.");

        return app;
    }

    private static async Task<Ok<UploadedFileResponse>> UploadAsync(ClaimsPrincipal user, ResourceService s, HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType)
        {
            throw new ResourceException(400, "no_file", "Aucun fichier reçu.");
        }

        var form = await request.ReadFormAsync(ct);
        var files = new List<(string, byte[])>();
        foreach (var file in form.Files)
        {
            if (file.Length > ResourceLimits.MaxFileBytes)
            {
                throw new ResourceException(413, "file_too_large", "Fichier trop lourd : 20 Mo au maximum.");
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);
            files.Add((file.FileName, buffer.ToArray()));
        }

        return TypedResults.Ok(await s.UploadAsync(await Caller(user, s, ct), files, ct));
    }

    private static Task<CallerProfile> Caller(ClaimsPrincipal user, ResourceService s, CancellationToken ct) =>
        s.ProfileAsync(
            Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value),
            user.FindFirst(AppClaims.Role)?.Value ?? string.Empty,
            Guid.TryParse(user.FindFirst(AppClaims.GroupId)?.Value, out var g) ? g : null,
            ct);
}
