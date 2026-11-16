using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;
using Microsoft.AspNetCore.Mvc;

namespace FsmHub.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AuthJourneyTests(FsmHubApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public async Task Register_verify_login_refresh_logout()
    {
        // 1. Inscription : connecté directement, compte non vérifié.
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        Assert.False(student.User.IsVerified);
        Assert.Equal(UserRole.Etudiant, student.User.Role);
        Assert.Equal("LEEA1TD1TP1", student.User.Group!.FullName);

        // 2. Adresse non universitaire refusée.
        var wrongDomain = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest("sami@gmail.com"), student.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, wrongDomain.StatusCode);

        // 3. Envoi du code, puis renvoi immédiat refusé (anti-spam 60 s).
        var universityEmail = ApiDriver.UniqueUniversityEmail();
        var send = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest(universityEmail), student.AccessToken);
        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);
        var code = await _api.Emails.WaitForCodeAsync(universityEmail);

        var resend = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest(universityEmail), student.AccessToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, resend.StatusCode);

        // 4. Mauvais code : essais restants indiqués.
        var wrongCode = code == "000000" ? "111111" : "000000";
        var wrong = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email/confirm",
            new ConfirmUniversityVerificationRequest(wrongCode), student.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        var problem = await wrong.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
        Assert.Equal("invalid_code", problem!.Extensions["code"]!.ToString());
        Assert.Equal("4", problem.Extensions["remainingAttempts"]!.ToString());

        // 5. Bon code : compte vérifié, nouveaux tokens.
        var confirm = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email/confirm",
            new ConfirmUniversityVerificationRequest(code), student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        await ApiDriver.UpdateSessionAsync(student, confirm);
        Assert.True(student.User.IsVerified);
        Assert.Equal(VerificationMethod.UniversityEmail, student.User.VerificationMethod);
        Assert.Equal(universityEmail, student.User.UniversityEmail);

        // 6. Connexion sur un autre « appareil ».
        var device = await _api.LoginAsync(student.Email, student.Password);
        Assert.True(device.User.IsVerified);

        // 7. Refresh : rotation du refresh token.
        var oldCookie = device.RefreshCookie;
        var refresh = await _api.RefreshAsync(device);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.NotEqual(oldCookie, device.RefreshCookie);
        await _api.GetMeAsync(device);

        // 8. Rejouer l'ancien refresh token = vol présumé : la session entière est révoquée.
        var replay = await _api.SendAsync(HttpMethod.Post, "/api/auth/refresh", refreshCookie: oldCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.RefreshAsync(device)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _api.SendAsync(HttpMethod.Get, "/api/auth/me", accessToken: device.AccessToken)).StatusCode);

        // 9. La session du premier appareil n'est pas touchée ; logout la révoque.
        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(student)).StatusCode);
        var logout = await _api.SendAsync(HttpMethod.Post, "/api/auth/logout", refreshCookie: student.RefreshCookie);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.RefreshAsync(student)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _api.SendAsync(HttpMethod.Get, "/api/auth/me", accessToken: student.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Same_error_for_unknown_email_and_wrong_password()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);

        var wrongPassword = await _api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(student.Email, "pas-le-bon-mdp"));
        var unknownEmail = await _api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(ApiDriver.UniqueEmail(), "pas-le-bon-mdp"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        // Corps identiques, au traceId près (propre à chaque requête).
        var a = (await wrongPassword.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options))!;
        var b = (await unknownEmail.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options))!;
        Assert.Equal((a.Status, a.Title, a.Detail, a.Extensions["code"]!.ToString()),
                     (b.Status, b.Title, b.Detail, b.Extensions["code"]!.ToString()));
        Assert.Equal("invalid_credentials", a.Extensions["code"]!.ToString());
    }

    [Fact]
    public async Task Five_failed_logins_lock_the_account_temporarily()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);

        for (var i = 0; i < 5; i++)
        {
            var failed = await _api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(student.Email, "mauvais-mdp"));
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // Même le bon mot de passe est refusé pendant le blocage.
        var locked = await _api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(student.Email, student.Password));
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
    }

    [Fact]
    public async Task Forgot_password_works_with_the_university_email_and_revokes_all_sessions()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        await _api.VerifyWithUniversityEmailAsync(student);
        var universityEmail = student.User.UniversityEmail!;

        // Même réponse pour une adresse inconnue.
        var unknown = await _api.SendAsync(HttpMethod.Post, "/api/auth/password/forgot", new ForgotPasswordRequest(ApiDriver.UniqueEmail()));
        Assert.Equal(HttpStatusCode.Accepted, unknown.StatusCode);

        var forgot = await _api.SendAsync(HttpMethod.Post, "/api/auth/password/forgot", new ForgotPasswordRequest(universityEmail));
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        var code = await _api.Emails.WaitForCodeAsync(universityEmail);

        const string newPassword = "Nouveau-mdp-456";
        var reset = await _api.SendAsync(HttpMethod.Post, "/api/auth/password/reset",
            new ResetPasswordRequest(universityEmail, code, newPassword, newPassword));
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.RefreshAsync(student)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _api.SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(student.Email, student.Password))).StatusCode);
        await _api.LoginAsync(student.Email, newPassword);
    }
}
