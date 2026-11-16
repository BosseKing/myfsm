using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;
using Microsoft.AspNetCore.Mvc;

namespace FsmHub.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AccountRulesTests(FsmHubApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public void Bootstrap_admin_must_change_password_before_using_admin_endpoints()
    {
        var first = factory.AdminFirstLogin!;

        Assert.True(first.MustChangePassword);
        Assert.Equal(HttpStatusCode.Forbidden, first.AdminEndpointBeforeChange);
        Assert.Equal(HttpStatusCode.OK, first.ChangePassword);
        Assert.False(first.MustChangePasswordAfterChange);
        Assert.Equal(HttpStatusCode.OK, first.AdminEndpointAfterChange);
        Assert.Equal(HttpStatusCode.Unauthorized, first.LoginWithBootstrapPasswordAfterChange);
    }

    [Fact]
    public async Task University_address_cannot_be_used_as_personal_email()
    {
        var response = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
            new RegisterRequest("Sami", "Trabelsi", "sami.trabelsi@fsm.u-monastir.tn", "MotDePasse-123", "MotDePasse-123",
                factory.GroupIds["LEEA1TD1TP1"]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Json.Options);
        Assert.Equal(EmailRules.PersonalEmailMessage, Assert.Single(problem!.Errors["email"]));
    }

    [Fact]
    public async Task Admin_cannot_invite_with_a_university_address()
    {
        var admin = await _api.LoginAdminAsync();
        var response = await _api.SendAsync(HttpMethod.Post, "/api/admin/users",
            new InviteUserRequest("Prof", "X", $"prof.{Guid.NewGuid():N}@fsm.u-monastir.tn", UserRole.Enseignant), admin.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delegate_who_changes_class_becomes_a_student_again()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        await _api.VerifyWithUniversityEmailAsync(student);
        var admin = await _api.LoginAdminAsync();
        await _api.SendAsync(HttpMethod.Put, $"/api/admin/users/{student.User.Id}/role", new ChangeRoleRequest(UserRole.Delegue), admin.AccessToken);
        await _api.RefreshAsync(student);
        Assert.Equal(UserRole.Delegue, student.User.Role);

        var change = await _api.SendAsync(HttpMethod.Put, "/api/me/group",
            new ChangeGroupRequest(factory.GroupIds["LEEA1TD2TP3"]), student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        await ApiDriver.UpdateSessionAsync(student, change);

        // Le nouveau JWT porte déjà le rôle Etudiant : plus d'accès aux endpoints délégué.
        Assert.Equal(UserRole.Etudiant, student.User.Role);
        Assert.Equal(UserRole.Etudiant, (await _api.GetMeAsync(student)).Role);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _api.SendAsync(HttpMethod.Get, "/api/delegate/students", accessToken: student.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Wrong_current_password_is_refused_when_changing_password()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        var response = await _api.SendAsync(HttpMethod.Post, "/api/auth/password/change",
            new ChangePasswordRequest("pas-le-bon", "Nouveau-mdp-789", "Nouveau-mdp-789"), student.AccessToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
        Assert.Equal("invalid_current_password", problem!.Extensions["code"]!.ToString());
    }
}
