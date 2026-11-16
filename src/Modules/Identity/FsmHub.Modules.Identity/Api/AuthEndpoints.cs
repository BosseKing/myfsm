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

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").WithTags("Auth");

        auth.MapPost("/register", Register)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<RegisterRequest>()
            .WithName("Register")
            .WithSummary("Inscription d'un étudiant (compte non vérifié, accès limité). Connecte directement.");

        auth.MapPost("/login", Login)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<LoginRequest>()
            .WithName("Login")
            .WithSummary("Connexion par e-mail personnel + mot de passe. Pose le cookie du refresh token.");

        auth.MapPost("/refresh", Refresh)
            .AllowAnonymous()
            .WithName("RefreshToken")
            .WithSummary("Nouvel access token à partir du cookie de refresh (rotation du refresh token).");

        auth.MapPost("/logout", Logout)
            .AllowAnonymous()
            .WithName("Logout")
            .WithSummary("Déconnecte l'appareil courant (révoque la session du cookie).");

        auth.MapPost("/logout-all", LogoutAll)
            .RequireAuthorization(AuthPolicies.AllowIncompleteAccount)
            .WithName("LogoutAllDevices")
            .WithSummary("Déconnecte tous les appareils de l'utilisateur.");

        auth.MapGet("/me", Me)
            .RequireAuthorization(AuthPolicies.AllowIncompleteAccount)
            .WithName("GetCurrentUser")
            .WithSummary("Profil de l'utilisateur connecté.");

        auth.MapPost("/password/forgot", ForgotPassword)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<ForgotPasswordRequest>()
            .WithName("ForgotPassword")
            .WithSummary("Envoie un code (valable 1 h) à l'e-mail personnel ou universitaire vérifié. Toujours 202.");

        auth.MapPost("/password/reset", ResetPassword)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<ResetPasswordRequest>()
            .WithName("ResetPassword")
            .WithSummary("Nouveau mot de passe avec le code reçu. Révoque toutes les sessions.");

        auth.MapPost("/password/change", ChangePassword)
            .RequireAuthorization(AuthPolicies.AllowIncompleteAccount)
            .RequireRateLimiting(RateLimitPolicies.Auth)
            .WithValidation<ChangePasswordRequest>()
            .WithName("ChangePassword")
            .WithSummary("Change le mot de passe (obligatoire si mustChangePassword). Déconnecte les autres appareils, renvoie de nouveaux tokens.");
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> ChangePassword(
        ChangePasswordRequest request, IUserContext user, AuthService auth, AuthResponseFactory responses, HttpResponse http, CancellationToken ct)
    {
        var result = await auth.ChangePasswordAsync(user.UserId, request, ct);
        return result.IsSuccess ? TypedResults.Ok(await responses.CreateAsync(result.Value, http, ct)) : result.Error.ToProblem();
    }

    private static async Task<Results<Created<AuthResponse>, ProblemHttpResult>> Register(
        RegisterRequest request, AuthService auth, AuthResponseFactory responses, HttpResponse http, CancellationToken ct)
    {
        var result = await auth.RegisterAsync(request, ct);
        if (!result.IsSuccess)
        {
            return result.Error.ToProblem();
        }

        return TypedResults.Created("/api/auth/me", await responses.CreateAsync(result.Value, http, ct));
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> Login(
        LoginRequest request, AuthService auth, AuthResponseFactory responses, HttpResponse http, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        return result.IsSuccess
            ? TypedResults.Ok(await responses.CreateAsync(result.Value, http, ct))
            : result.Error.ToProblem();
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> Refresh(
        HttpContext http, SessionService sessions, AuthResponseFactory responses, CancellationToken ct)
    {
        var result = await sessions.RefreshAsync(responses.ReadRefreshToken(http.Request), ct);
        if (!result.IsSuccess)
        {
            responses.ClearCookie(http.Response);
            return result.Error.ToProblem();
        }

        return TypedResults.Ok(await responses.CreateAsync(result.Value, http.Response, ct));
    }

    private static async Task<NoContent> Logout(HttpContext http, SessionService sessions, AuthResponseFactory responses, CancellationToken ct)
    {
        await sessions.LogoutAsync(responses.ReadRefreshToken(http.Request), ct);
        responses.ClearCookie(http.Response);
        return TypedResults.NoContent();
    }

    private static async Task<NoContent> LogoutAll(
        IUserContext user, HttpResponse http, SessionService sessions, AuthResponseFactory responses, CancellationToken ct)
    {
        await sessions.RevokeAllAsync(user.UserId, "logout_all", ct);
        responses.ClearCookie(http);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<CurrentUserResponse>, ProblemHttpResult>> Me(IUserContext user, AuthService auth, CancellationToken ct)
    {
        var result = await auth.GetCurrentUserAsync(user.UserId, ct);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    private static async Task<Accepted> ForgotPassword(ForgotPasswordRequest request, PasswordResetService service, CancellationToken ct)
    {
        await service.RequestAsync(request, ct);
        return TypedResults.Accepted((string?)null);
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> ResetPassword(
        ResetPasswordRequest request, PasswordResetService service, CancellationToken ct)
    {
        var result = await service.ResetAsync(request, ct);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
    }
}
