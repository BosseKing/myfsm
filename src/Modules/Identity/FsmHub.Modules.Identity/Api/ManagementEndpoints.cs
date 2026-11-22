using FsmHub.Infrastructure.Http;
using FsmHub.Infrastructure.Validation;
using FsmHub.Modules.Identity.Application;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FsmHub.Modules.Identity.Api;

/// <summary>Endpoints délégué et admin.</summary>
internal static class ManagementEndpoints
{
    public static void MapManagementEndpoints(this IEndpointRouteBuilder app)
    {
        // ----- Délégué -----
        var @delegate = app.MapGroup("/api/delegate").WithTags("Delegate").RequireAuthorization(AuthPolicies.Delegate);

        @delegate.MapGet("/students", ListClassmates)
            .WithName("ListClassmates")
            .WithSummary("Étudiants de la classe du délégué (filtrée côté serveur, quels que soient les paramètres).");

        @delegate.MapPost("/students/{studentId:guid}/verify", VerifyClassmate)
            .WithName("VerifyClassmate")
            .WithSummary("Valide manuellement un étudiant de SA classe (404 sinon).");

        // ----- Admin -----
        var admin = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(AuthPolicies.Admin);

        admin.MapGet("/stats/accounts", async (AdminUserService service, CancellationToken ct) => TypedResults.Ok(await service.StatsAsync(ct)))
            .WithName("AdminAccountStats")
            .WithSummary("Chiffres des comptes (tableau de bord).");

        admin.MapGet("/users", ListUsers).WithName("AdminListUsers").WithSummary("Recherche paginée des utilisateurs.");

        admin.MapPost("/users", InviteUser)
            .WithValidation<InviteUserRequest>()
            .WithName("AdminInviteUser")
            .WithSummary("Crée un compte Enseignant / Admin et envoie un lien d'invitation (7 jours).");

        admin.MapPost("/users/{userId:guid}/invitation", ResendInvitation)
            .WithName("AdminResendInvitation")
            .WithSummary("Renvoie un nouveau lien d'invitation (l'ancien est invalidé).");

        admin.MapPut("/users/{userId:guid}/role", ChangeRole)
            .WithValidation<ChangeRoleRequest>()
            .WithName("AdminChangeUserRole")
            .WithSummary("Passe un étudiant délégué (ou l'inverse).");

        admin.MapPost("/users/{userId:guid}/verify", VerifyUser)
            .WithName("AdminVerifyStudent")
            .WithSummary("Valide manuellement n'importe quel étudiant.");

        admin.MapPost("/users/{userId:guid}/unverify", UnverifyUser)
            .WithName("AdminUnverifyStudent")
            .WithSummary("Retire la vérification d'un étudiant (validation faite par erreur) ; un délégué redevient étudiant ; sessions révoquées.");

        admin.MapPost("/users/{userId:guid}/suspend", Suspend)
            .WithName("AdminSuspendUser")
            .WithSummary("Suspend un compte et révoque toutes ses sessions.");

        admin.MapPost("/users/{userId:guid}/reactivate", Reactivate)
            .WithName("AdminReactivateUser")
            .WithSummary("Réactive un compte suspendu.");

        admin.MapPost("/academic-year/reset-groups", StartNewAcademicYear)
            .WithName("AdminStartNewAcademicYear")
            .WithSummary("Nouvelle année universitaire : tous les étudiants doivent rechoisir leur classe.");
    }

    private static async Task<Ok<IReadOnlyList<ClassmateResponse>>> ListClassmates(
        IUserContext user, DelegateService service, bool? verified, CancellationToken ct) =>
        TypedResults.Ok(await service.ListClassmatesAsync(user.UserId, verified, ct));

    private static async Task<Results<Ok<ClassmateResponse>, ProblemHttpResult>> VerifyClassmate(
        Guid studentId, IUserContext user, DelegateService service, CancellationToken ct)
    {
        var result = await service.VerifyClassmateAsync(user.UserId, studentId, ct);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    private static async Task<Ok<AdminUserPageResponse>> ListUsers([AsParameters] AdminUserQuery query, AdminUserService service, CancellationToken ct) =>
        TypedResults.Ok(await service.ListAsync(query, ct));

    private static async Task<Results<Created<AdminUserResponse>, ProblemHttpResult>> InviteUser(
        InviteUserRequest request, InvitationService service, CancellationToken ct)
    {
        var result = await service.InviteAsync(request, ct);
        return result.IsSuccess ? TypedResults.Created($"/api/admin/users/{result.Value.Id}", result.Value) : result.Error.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ResendInvitation(Guid userId, InvitationService service, CancellationToken ct) =>
        ToNoContent(await service.ResendAsync(userId, ct));

    private static async Task<Results<NoContent, ProblemHttpResult>> ChangeRole(
        Guid userId, ChangeRoleRequest request, AdminUserService service, CancellationToken ct) =>
        ToNoContent(await service.ChangeRoleAsync(userId, request.Role, ct));

    private static async Task<Results<Ok<AdminUserResponse>, ProblemHttpResult>> VerifyUser(
        Guid userId, IUserContext admin, AdminUserService service, CancellationToken ct)
    {
        var result = await service.VerifyStudentAsync(admin.UserId, userId, ct);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    private static async Task<Results<Ok<AdminUserResponse>, ProblemHttpResult>> UnverifyUser(Guid userId, AdminUserService service, CancellationToken ct)
    {
        var result = await service.RevokeVerificationAsync(userId, ct);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Suspend(
        Guid userId, IUserContext admin, AdminUserService service, CancellationToken ct) =>
        ToNoContent(await service.SuspendAsync(admin.UserId, userId, ct));

    private static async Task<Results<NoContent, ProblemHttpResult>> Reactivate(Guid userId, AdminUserService service, CancellationToken ct) =>
        ToNoContent(await service.ReactivateAsync(userId, ct));

    private static async Task<Ok<AcademicYearResetResponse>> StartNewAcademicYear(AdminUserService service, CancellationToken ct) =>
        TypedResults.Ok(await service.StartNewAcademicYearAsync(ct));

    private static Results<NoContent, ProblemHttpResult> ToNoContent(FsmHub.SharedKernel.Results.Result result) =>
        result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
}
