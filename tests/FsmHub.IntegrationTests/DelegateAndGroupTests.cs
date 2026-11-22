using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;

namespace FsmHub.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class DelegateAndGroupTests(FsmHubApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    /// <summary>Délégué vérifié de la classe <paramref name="groupName"/>.</summary>
    private async Task<TestSession> CreateDelegateAsync(string groupName)
    {
        var delegateSession = await _api.RegisterAsync(factory.GroupIds[groupName]);
        await _api.VerifyWithUniversityEmailAsync(delegateSession);

        var admin = await _api.LoginAdminAsync();
        var promote = await _api.SendAsync(HttpMethod.Put, $"/api/admin/users/{delegateSession.User.Id}/role",
            new ChangeRoleRequest(UserRole.Delegue), admin.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);

        // Le rôle apparaît dans le JWT au refresh suivant.
        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(delegateSession)).StatusCode);
        Assert.Equal(UserRole.Delegue, delegateSession.User.Role);
        return delegateSession;
    }

    [Fact]
    public async Task The_admin_can_revoke_a_verification_and_a_delegate_becomes_a_student_again()
    {
        var delegateSession = await CreateDelegateAsync("LEEA1TD1TP2");
        var admin = await _api.LoginAdminAsync();

        var revoked = await _api.SendAsync(HttpMethod.Post, $"/api/admin/users/{delegateSession.User.Id}/unverify", accessToken: admin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
        var user = (await revoked.Content.ReadFromJsonAsync<AdminUserResponse>(Json.Options))!;
        Assert.False(user.IsVerified);
        Assert.Equal(UserRole.Etudiant, user.Role);

        // Sessions révoquées : le jeton de refresh ne marche plus, l'accès limité s'applique à la reconnexion.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.RefreshAsync(delegateSession)).StatusCode);
        var again = await _api.LoginAsync(delegateSession.Email, delegateSession.Password);
        Assert.False(again.User.IsVerified);

        // Idempotent, et une nouvelle validation reste possible.
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, $"/api/admin/users/{delegateSession.User.Id}/unverify", accessToken: admin.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, $"/api/admin/users/{delegateSession.User.Id}/verify", accessToken: admin.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Delegate_cannot_verify_a_student_from_another_class()
    {
        var delegateSession = await CreateDelegateAsync("LEEA1TD1TP2");
        var classmate = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP2"]);
        var otherClass = await _api.RegisterAsync(factory.GroupIds["MPI1TD1TP1"]);

        // La liste ne contient que la classe du délégué, même si on tente de passer une autre classe.
        var list = await _api.SendAsync(HttpMethod.Get,
            $"/api/delegate/students?groupId={factory.GroupIds["MPI1TD1TP1"]}", accessToken: delegateSession.AccessToken);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var students = (await list.Content.ReadFromJsonAsync<List<ClassmateResponse>>(Json.Options))!;
        Assert.Contains(students, s => s.Id == classmate.User.Id);
        Assert.DoesNotContain(students, s => s.Id == otherClass.User.Id);
        Assert.DoesNotContain(students, s => s.Id == delegateSession.User.Id);

        // Valider un étudiant d'une autre classe : 404 et toujours non vérifié.
        var forbidden = await _api.SendAsync(HttpMethod.Post,
            $"/api/delegate/students/{otherClass.User.Id}/verify", accessToken: delegateSession.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        Assert.False((await _api.GetMeAsync(otherClass)).IsVerified);

        // Valider un camarade de sa classe : OK.
        var ok = await _api.SendAsync(HttpMethod.Post,
            $"/api/delegate/students/{classmate.User.Id}/verify", accessToken: delegateSession.AccessToken);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var me = await _api.GetMeAsync(classmate);
        Assert.True(me.IsVerified);
        Assert.Equal(VerificationMethod.Delegate, me.VerificationMethod);
    }

    [Fact]
    public async Task Unverified_or_plain_student_cannot_use_delegate_endpoints()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP2"]);
        var target = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP2"]);

        var response = await _api.SendAsync(HttpMethod.Post,
            $"/api/delegate/students/{target.User.Id}/verify", accessToken: student.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Changing_group_returns_new_tokens_and_second_change_is_free_within_24h()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        var oldAccessToken = student.AccessToken;

        var change = await _api.SendAsync(HttpMethod.Put, "/api/me/group",
            new ChangeGroupRequest(factory.GroupIds["LEEA1TD2TP3"]), student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        await ApiDriver.UpdateSessionAsync(student, change);
        Assert.NotEqual(oldAccessToken, student.AccessToken);
        Assert.Equal("LEEA1TD2TP3", student.User.Group!.FullName);

        var again = await _api.SendAsync(HttpMethod.Put, "/api/me/group",
            new ChangeGroupRequest(factory.GroupIds["LEEA1TD1TP1"]), student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);

        // Le nouveau refresh token fonctionne.
        await ApiDriver.UpdateSessionAsync(student, again);
        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(student)).StatusCode);
    }

    [Fact]
    public async Task New_academic_year_blocks_everything_but_group_choice_me_and_logout()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        var admin = await _api.LoginAdminAsync();

        var reset = await _api.SendAsync(HttpMethod.Post, "/api/admin/academic-year/reset-groups", accessToken: admin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        // Nouveau token → claim must_reselect_group = true.
        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(student)).StatusCode);
        Assert.True(student.User.MustReselectGroup);

        var blocked = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest(ApiDriver.UniqueUniversityEmail()), student.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.True((await _api.GetMeAsync(student)).MustReselectGroup);

        var choose = await _api.SendAsync(HttpMethod.Put, "/api/me/group",
            new ChangeGroupRequest(factory.GroupIds["LEEA1TD1TP1"]), student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, choose.StatusCode);
        await ApiDriver.UpdateSessionAsync(student, choose);
        Assert.False(student.User.MustReselectGroup);

        var allowed = await _api.SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest(ApiDriver.UniqueUniversityEmail()), student.AccessToken);
        Assert.Equal(HttpStatusCode.Accepted, allowed.StatusCode);
    }

    [Fact]
    public async Task Group_tree_is_public_and_sync_requires_api_key_or_admin()
    {
        var tree = await _api.SendAsync(HttpMethod.Get, "/api/groups/tree");
        Assert.Equal(HttpStatusCode.OK, tree.StatusCode);

        var anonymous = await _api.SendAsync(HttpMethod.Post, "/api/admin/groups/sync",
            new { groups = new[] { new { edupageId = "x", name = "LEEA1" } } });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        var asStudent = await _api.SendAsync(HttpMethod.Post, "/api/admin/groups/sync",
            new { groups = new[] { new { edupageId = "x", name = "LEEA1" } } }, student.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, asStudent.StatusCode);
    }
}
