using System.Security.Claims;
using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Classroom.Api;

/// <summary>Classroom (feature flag CLASSROOM_ENABLED) : 404 feature_disabled tant qu'il est désactivé, sauf /me.</summary>
internal static class ClassroomEndpoints
{
    /// <summary>Un envoi : un fichier de 25 Mo, ou des photos assemblées en un PDF.</summary>
    private const long MaxRequestBytes = 30L * 1024 * 1024;

    public static IEndpointRouteBuilder MapClassroomEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/classroom/me", async (ClaimsPrincipal user, ClassroomAccess access, CourseService s, CancellationToken ct) =>
                TypedResults.Ok(await s.MeAsync(await Caller(user, access, ct), ct)))
            .WithTags("Classroom")
            .RequireAuthorization(AuthPolicies.Authenticated)
            .WithName("GetClassroomMe")
            .WithSummary("Classroom activé ? Onglet « Cours » affiché (inscrit à un cours, enseignant pilote ou avec un cours) ?");

        var g = Group(app.MapGroup("/api/classroom"), AuthPolicies.VerifiedUser);
        MapCourses(g);
        MapContent(g);
        MapAssignments(g);

        var admin = Group(app.MapGroup("/api/admin/classroom"), AuthPolicies.Admin);
        admin.MapGet("/pilots", async (CourseService s, CancellationToken ct) => TypedResults.Ok(await s.PilotsAsync(ct)))
            .WithName("GetPilotTeachers").WithSummary("Enseignants autorisés à créer des cours (phase pilote).");
        admin.MapPut("/pilots/{userId:guid}", async (ClaimsPrincipal user, ClassroomAccess access, CourseService s, Guid userId, CancellationToken ct) =>
                TypedResults.Ok(await s.AddPilotAsync(await Caller(user, access, ct), userId, ct)))
            .WithName("AddPilotTeacher");
        admin.MapDelete("/pilots/{userId:guid}", async (CourseService s, Guid userId, CancellationToken ct) => TypedResults.Ok(await s.RemovePilotAsync(userId, ct)))
            .WithName("RemovePilotTeacher").WithSummary("Retire l'autorisation de créer des cours (les cours existants restent).");
        admin.MapPost("/courses", async (ClaimsPrincipal user, ClassroomAccess access, CourseService s, AdminCourseRequest request, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateForTeacherAsync(await Caller(user, access, ct), request, ct)))
            .WithName("AdminCreateCourse").WithSummary("Créer un cours pour un enseignant (il en devient le propriétaire).");

        app.MapGet("/api/admin/storage", async (CourseService s, CancellationToken ct) => TypedResults.Ok(await s.StorageAsync(ct)))
            .WithTags("Classroom")
            .RequireAuthorization(AuthPolicies.Admin)
            .WithName("GetStorageReport")
            .WithSummary("Espace de stockage par module et par cours, avec l'alerte à 80 % (tous modules, même Classroom désactivé).");
        return app;
    }

    private static RouteGroupBuilder Group(RouteGroupBuilder group, string policy) =>
        group.WithTags("Classroom")
            .RequireAuthorization(policy)
            .AddEndpointFilter(async (context, next) =>
            {
                var options = context.HttpContext.RequestServices.GetRequiredService<IOptions<ClassroomOptions>>();
                if (!options.Value.Enabled)
                {
                    return TypedResults.Problem(title: "feature_disabled", detail: "Le Classroom n'est pas activé.", statusCode: StatusCodes.Status404NotFound,
                        extensions: new Dictionary<string, object?> { ["code"] = "feature_disabled" });
                }

                try
                {
                    return await next(context);
                }
                catch (ClassroomException ex)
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

    // ======================= Cours =======================

    private static void MapCourses(RouteGroupBuilder g)
    {
        g.MapGet("/courses", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, CancellationToken ct) =>
                TypedResults.Ok(await s.ListAsync(await Caller(u, a, ct), ct)))
            .WithName("ListCourses").WithSummary("Mes cours : actifs, archivés, anciens (mes rendus et mes notes seulement).");
        g.MapPost("/courses", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, CourseRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateAsync(await Caller(u, a, ct), r, ct)))
            .WithName("CreateCourse").WithSummary("Enseignant pilote : créer un cours.");
        g.MapGet("/courses/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetCourse");
        g.MapPut("/courses/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, CourseRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("UpdateCourse");
        g.MapPost("/courses/{id:guid}/archive", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.ArchiveAsync(await Caller(u, a, ct), id, true, ct)))
            .WithName("ArchiveCourse").WithSummary("Fin de semestre : lecture seule (propriétaire ou administration).");
        g.MapPost("/courses/{id:guid}/unarchive", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.ArchiveAsync(await Caller(u, a, ct), id, false, ct)))
            .WithName("UnarchiveCourse");
        g.MapPost("/courses/{id:guid}/code", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RegenerateCodeAsync(await Caller(u, a, ct), id, ct)))
            .WithName("RegenerateCourseCode");
        g.MapGet("/subjects", async (CourseService s, string program, int level, CancellationToken ct) =>
                TypedResults.Ok(await s.SubjectsAsync(program, level, ct)))
            .WithName("GetCourseSubjects").WithSummary("Matières de l'emploi du temps d'une filière et d'un niveau.");
        g.MapGet("/teacher-options", async (CourseService s, string? q, CancellationToken ct) => TypedResults.Ok(await s.TeacherOptionsAsync(q, ct)))
            .WithName("SearchCourseTeachers").WithSummary("Comptes enseignants (co-enseignants, pilote).");
        g.MapPost("/courses/{id:guid}/teachers", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, UserIdRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.AddTeacherAsync(await Caller(u, a, ct), id, r.UserId, ct)))
            .WithName("AddCourseTeacher");
        g.MapDelete("/courses/{id:guid}/teachers/{userId:guid}", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, Guid userId, CancellationToken ct) =>
            {
                await s.RemoveTeacherAsync(await Caller(u, a, ct), id, userId, ct);
                return TypedResults.NoContent();
            })
            .WithName("RemoveCourseTeacher");
        g.MapGet("/courses/{id:guid}/people", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.PeopleAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetCoursePeople");
        g.MapPost("/courses/{id:guid}/people/{userId:guid}/remove", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, Guid userId, CancellationToken ct) =>
                TypedResults.Ok(await s.RemoveStudentAsync(await Caller(u, a, ct), id, userId, ct)))
            .WithName("RemoveCourseStudent");
        g.MapPost("/courses/{id:guid}/people/{userId:guid}/restore", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, Guid userId, CancellationToken ct) =>
                TypedResults.Ok(await s.RestoreStudentAsync(await Caller(u, a, ct), id, userId, ct)))
            .WithName("RestoreCourseStudent");
        g.MapPost("/courses/{id:guid}/requests/{userId:guid}/accept", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, Guid userId, CancellationToken ct) =>
                TypedResults.Ok(await s.DecideRequestAsync(await Caller(u, a, ct), id, userId, true, ct)))
            .WithName("AcceptCourseRequest");
        g.MapPost("/courses/{id:guid}/requests/{userId:guid}/refuse", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, Guid id, Guid userId, CancellationToken ct) =>
                TypedResults.Ok(await s.DecideRequestAsync(await Caller(u, a, ct), id, userId, false, ct)))
            .WithName("RefuseCourseRequest");
        g.MapPost("/join", async (ClaimsPrincipal u, ClassroomAccess a, CourseService s, JoinCourseRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.JoinAsync(await Caller(u, a, ct), r, ct)))
            .WithName("JoinCourse").WithSummary("Demande d'inscription avec le code d'accès (validée par un enseignant).");
        g.MapGet("/todo", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, int? days, CancellationToken ct) =>
                TypedResults.Ok(await s.ToDoAsync(await Caller(u, a, ct), days, ct)))
            .WithName("GetCourseToDo").WithSummary("À rendre, trié par date limite (days=7 : carte « À rendre bientôt »).");
        g.MapGet("/courses/{id:guid}/grades.csv", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
            {
                var (content, name) = await s.GradesCsvAsync(await Caller(u, a, ct), id, ct);
                return TypedResults.File(content, "text/csv; charset=utf-8", name);
            })
            .WithName("ExportCourseGrades").WithSummary("Notes du cours en CSV (« ; », UTF-8 avec BOM, formules neutralisées).");
    }

    // ======================= Flux et supports =======================

    private static void MapContent(RouteGroupBuilder g)
    {
        g.MapGet("/courses/{id:guid}/posts", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.FeedAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetCourseFeed");
        g.MapPost("/courses/{id:guid}/posts", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CoursePostRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreatePostAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("CreateCoursePost");
        g.MapPut("/posts/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CoursePostRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdatePostAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("UpdateCoursePost");
        g.MapDelete("/posts/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
            {
                await s.DeletePostAsync(await Caller(u, a, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteCoursePost");
        g.MapPost("/posts/{id:guid}/comments", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CourseCommentRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CommentAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("CommentCoursePost");
        g.MapDelete("/comments/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.DeleteCommentAsync(await Caller(u, a, ct), id, ct)))
            .WithName("DeleteCourseComment");
        g.MapPost("/comments/{id:guid}/reports", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CourseReportRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ReportCommentAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("ReportCourseComment");
        g.MapPost("/comments/{id:guid}/restore", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RestoreCommentAsync(await Caller(u, a, ct), id, ct)))
            .WithName("RestoreCourseComment");

        g.MapGet("/courses/{id:guid}/chapters", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.ChaptersAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetCourseChapters");
        g.MapPost("/courses/{id:guid}/chapters", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, ChapterRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateChapterAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("CreateCourseChapter");
        g.MapPut("/courses/{id:guid}/chapters/order", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, OrderRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ReorderChaptersAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("ReorderCourseChapters");
        g.MapPut("/chapters/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, ChapterRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateChapterAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("UpdateCourseChapter");
        g.MapDelete("/chapters/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.DeleteChapterAsync(await Caller(u, a, ct), id, ct)))
            .WithName("DeleteCourseChapter");
        g.MapPut("/chapters/{id:guid}/order", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, OrderRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ReorderMaterialsAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("ReorderCourseMaterials");
        g.MapPost("/courses/{id:guid}/materials", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, MaterialRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateMaterialAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("CreateCourseMaterial");
        g.MapPut("/materials/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, MaterialRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateMaterialAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("UpdateCourseMaterial");
        g.MapDelete("/materials/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ContentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.DeleteMaterialAsync(await Caller(u, a, ct), id, ct)))
            .WithName("DeleteCourseMaterial");

        g.MapPost("/courses/{id:guid}/files", UploadAsync)
            .WithName("UploadCourseFile")
            .WithSummary("Multipart, champ « files » ; purpose : Support, PieceJointe (enseignants) ou Rendu (étudiants inscrits). "
                + "Rendus : PDF, JPG, PNG, DOCX, PPTX, ZIP (jamais ouvert), 25 Mo ; plusieurs photos sont assemblées en un PDF.")
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .Accepts<IFormFileCollection>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
        g.MapGet("/files/{id:guid}/url", async (ClaimsPrincipal u, ClassroomAccess a, CourseFiles s, Guid id, bool? download, CancellationToken ct) =>
                TypedResults.Ok(await s.UrlAsync(await Caller(u, a, ct), id, download ?? false, ct)))
            .WithName("GetCourseFileUrl")
            .WithSummary("URL signée (5 min) : aperçu (PDF, images) ou téléchargement. Un rendu : ses auteurs et les enseignants seulement (404 sinon).")
            .ProducesProblem(StatusCodes.Status410Gone)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }

    private static async Task<Ok<CourseFileDto>> UploadAsync(ClaimsPrincipal user, ClassroomAccess access, CourseFiles s, HttpRequest request, Guid id, FilePurpose purpose, CancellationToken ct)
    {
        if (!request.HasFormContentType)
        {
            throw new ClassroomException(400, "no_file", "Aucun fichier reçu.");
        }

        var form = await request.ReadFormAsync(ct);
        var files = new List<(string, byte[])>();
        foreach (var file in form.Files)
        {
            if (file.Length > ClassroomRules.MaxSubmissionFileBytes)
            {
                throw new ClassroomException(413, "file_too_large", "Fichier trop lourd : 25 Mo au maximum.");
            }

            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);
            files.Add((file.FileName, buffer.ToArray()));
        }

        return TypedResults.Ok(await s.UploadAsync(await Caller(user, access, ct), id, purpose, files, ct));
    }

    // ======================= Devoirs =======================

    private static void MapAssignments(RouteGroupBuilder g)
    {
        g.MapGet("/courses/{id:guid}/assignments", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.ListAsync(await Caller(u, a, ct), id, ct)))
            .WithName("ListAssignments");
        g.MapPost("/courses/{id:guid}/assignments", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, AssignmentRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("CreateAssignment").WithSummary("Date limite et verrouillage des groupes en heure de Tunis (« 2026-12-01T23:59:59 »).");
        g.MapGet("/assignments/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetAssignment");
        g.MapPut("/assignments/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, AssignmentRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.UpdateAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("UpdateAssignment").WithSummary("Date limite modifiée : statuts recalculés, rappel décalé.");
        g.MapDelete("/assignments/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
            {
                await s.DeleteAsync(await Caller(u, a, ct), id, ct);
                return TypedResults.NoContent();
            })
            .WithName("DeleteAssignment").WithSummary("409 si le devoir a des rendus ou des notes.");

        g.MapGet("/assignments/{id:guid}/my-submission", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.MySubmissionAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetMySubmission").WithSummary("Mon statut, mes versions (accusé de réception), ma note publiée.");
        g.MapPost("/assignments/{id:guid}/my-submission", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, SubmitRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SubmitAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("Submit").WithSummary("Nouvelle version (10 fichiers, 50 Mo au plus), horodatée par le serveur.");
        g.MapGet("/assignments/{id:guid}/submissions", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.TableAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetSubmissionTable").WithSummary("Enseignants : tableau des rendus par étudiant ou par groupe.");
        g.MapGet("/submissions/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.SubmissionAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetSubmission").WithSummary("Enseignants : versions d'un rendu (404 pour un étudiant).");
        g.MapPut("/assignments/{id:guid}/grades/{userId:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid userId, GradeRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.GradeAsync(await Caller(u, a, ct), id, userId, r, ct)))
            .WithName("SetGrade").WithSummary("Note en brouillon (une note publiée reste publiée et l'étudiant est prévenu).");
        g.MapPut("/assignments/{id:guid}/groups/{groupId:guid}/grade", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, GradeRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.GradeGroupAsync(await Caller(u, a, ct), id, groupId, r, ct)))
            .WithName("SetGroupGrade").WithSummary("Note de groupe copiée pour chaque membre, puis ajustable.");
        g.MapPost("/assignments/{id:guid}/grades/publish", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, PublishGradesRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.PublishAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("PublishGrades").WithSummary("Publie les notes en brouillon (toutes, ou userIds).");
        g.MapPost("/assignments/{id:guid}/reopen", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, ReopenRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ReopenAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("ReopenSubmission").WithSummary("Rouvrir un rendu noté (étudiant ou groupe) : la note repasse en brouillon, l'étudiant est prévenu.");
        g.MapPost("/assignments/{id:guid}/extensions", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, ExtensionRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.ExtendAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("GrantExtension");
        g.MapDelete("/assignments/{id:guid}/extensions/{extensionId:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid extensionId, CancellationToken ct) =>
                TypedResults.Ok(await s.RemoveExtensionAsync(await Caller(u, a, ct), id, extensionId, ct)))
            .WithName("RemoveExtension");

        g.MapGet("/assignments/{id:guid}/groups", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GroupsAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetAssignmentGroups");
        g.MapPost("/assignments/{id:guid}/groups", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, CreateGroupRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.CreateGroupAsync(await Caller(u, a, ct), id, r, ct)))
            .WithName("CreateAssignmentGroup");
        g.MapPost("/assignments/{id:guid}/groups/{groupId:guid}/invite", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, GroupMembersRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.InviteAsync(await Caller(u, a, ct), id, groupId, r, ct)))
            .WithName("InviteToAssignmentGroup");
        g.MapPost("/assignments/{id:guid}/groups/{groupId:guid}/accept", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, CancellationToken ct) =>
                TypedResults.Ok(await s.RespondAsync(await Caller(u, a, ct), id, groupId, true, ct)))
            .WithName("AcceptAssignmentGroupInvitation");
        g.MapPost("/assignments/{id:guid}/groups/{groupId:guid}/decline", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, CancellationToken ct) =>
                TypedResults.Ok(await s.RespondAsync(await Caller(u, a, ct), id, groupId, false, ct)))
            .WithName("DeclineAssignmentGroupInvitation");
        g.MapPost("/assignments/{id:guid}/groups/{groupId:guid}/leave", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, CancellationToken ct) =>
                TypedResults.Ok(await s.LeaveGroupAsync(await Caller(u, a, ct), id, groupId, ct)))
            .WithName("LeaveAssignmentGroup");
        g.MapPut("/assignments/{id:guid}/groups/{groupId:guid}/members", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, GroupMembersRequest r, CancellationToken ct) =>
                TypedResults.Ok(await s.SetGroupMembersAsync(await Caller(u, a, ct), id, groupId, r, ct)))
            .WithName("SetAssignmentGroupMembers");
        g.MapDelete("/assignments/{id:guid}/groups/{groupId:guid}", async (ClaimsPrincipal u, ClassroomAccess a, AssignmentService s, Guid id, Guid groupId, CancellationToken ct) =>
                TypedResults.Ok(await s.DeleteGroupAsync(await Caller(u, a, ct), id, groupId, ct)))
            .WithName("DeleteAssignmentGroup");

        g.MapPost("/assignments/{id:guid}/export", async (ClaimsPrincipal u, ClassroomAccess a, ExportService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.RequestAsync(await Caller(u, a, ct), id, ct)))
            .WithName("ExportSubmissions").WithSummary("Archive ZIP de tous les rendus (préparée en arrière-plan, gardée 24 h).");
        g.MapGet("/exports/{id:guid}", async (ClaimsPrincipal u, ClassroomAccess a, ExportService s, Guid id, CancellationToken ct) =>
                TypedResults.Ok(await s.GetAsync(await Caller(u, a, ct), id, ct)))
            .WithName("GetSubmissionsExport");
    }

    private static Task<Caller> Caller(ClaimsPrincipal user, ClassroomAccess access, CancellationToken ct) =>
        access.CallerAsync(Guid.Parse(user.FindFirst(AppClaims.UserId)!.Value), user.FindFirst(AppClaims.Role)?.Value ?? string.Empty, ct);
}
