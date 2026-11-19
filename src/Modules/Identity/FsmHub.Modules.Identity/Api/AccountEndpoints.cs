using FsmHub.Infrastructure.Http;
using FsmHub.Infrastructure.Validation;
using FsmHub.Modules.Identity.Application;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Identity.Api;

/// <summary>Vérification universitaire, choix de classe, invitations.</summary>
internal static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var verification = app.MapGroup("/api/verification").WithTags("Verification")
            .RequireAuthorization(AuthPolicies.Authenticated);

        verification.MapPost("/university-email", SendUniversityCode)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<StartUniversityVerificationRequest>()
            .WithName("SendUniversityVerificationCode")
            .WithSummary("Envoie (ou renvoie, 60 s minimum entre deux envois) un code à 6 chiffres sur l'adresse @fsm.u-monastir.tn.");

        verification.MapPost("/university-email/confirm", ConfirmUniversityCode)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<ConfirmUniversityVerificationRequest>()
            .WithName("ConfirmUniversityVerification")
            .WithSummary("Valide le code (15 min, 5 essais). Renvoie de nouveaux tokens avec verified=true.");

        app.MapPut("/api/me/group", ChangeGroup)
            .WithTags("Me")
            .RequireAuthorization(AuthPolicies.AllowIncompleteAccount)
            .WithValidation<ChangeGroupRequest>()
            .WithName("ChangeMyGroup")
            .WithSummary("Change de classe (libre 24 h après l'inscription, puis 1 fois / 30 jours). Renvoie de nouveaux tokens.");

        app.MapPut("/api/me/search-visibility", async (SearchVisibilityRequest request, IUserContext user, FsmHub.Modules.Identity.Application.Abstractions.IIdentityDbContext db, TimeProvider clock, CancellationToken ct) =>
            {
                var me = await db.Users.FirstAsync(u => u.Id == user.UserId, ct);
                me.SetHideFromSearch(request.Hidden, clock.GetUtcNow());
                await db.SaveChangesAsync(ct);
                return TypedResults.NoContent();
            })
            .WithTags("Me")
            .RequireAuthorization(AuthPolicies.Authenticated)
            .WithName("SetSearchVisibility")
            .WithSummary("« Ne pas apparaître dans les recherches » (invitations dans les groupes).");

        app.MapPost("/api/invitations/accept", AcceptInvitation)
            .WithTags("Invitations")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<AcceptInvitationRequest>()
            .WithName("AcceptInvitation")
            .WithSummary("Active un compte Enseignant / Admin en choisissant son mot de passe.");
    }

    private static async Task<Results<Accepted<VerificationCodeSentResponse>, ProblemHttpResult>> SendUniversityCode(
        StartUniversityVerificationRequest request, IUserContext user, UniversityVerificationService service, CancellationToken ct)
    {
        var result = await service.SendCodeAsync(user.UserId, request, ct);
        return result.IsSuccess ? TypedResults.Accepted((string?)null, result.Value) : result.Error.ToProblem();
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> ConfirmUniversityCode(
        ConfirmUniversityVerificationRequest request,
        IUserContext user,
        UniversityVerificationService service,
        AuthResponseFactory responses,
        HttpResponse http,
        CancellationToken ct)
    {
        var result = await service.ConfirmAsync(user.UserId, request, ct);
        return result.IsSuccess ? TypedResults.Ok(await responses.CreateAsync(result.Value, http, ct)) : result.Error.ToProblem();
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> ChangeGroup(
        ChangeGroupRequest request,
        IUserContext user,
        GroupSelectionService service,
        AuthResponseFactory responses,
        HttpResponse http,
        CancellationToken ct)
    {
        var result = await service.ChangeGroupAsync(user.UserId, request, ct);
        return result.IsSuccess ? TypedResults.Ok(await responses.CreateAsync(result.Value, http, ct)) : result.Error.ToProblem();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> AcceptInvitation(
        AcceptInvitationRequest request, InvitationService service, CancellationToken ct)
    {
        var result = await service.AcceptAsync(request, ct);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
    }
}
