using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Contracts;
using Microsoft.Extensions.Logging;

namespace FsmHub.IntegrationTests;

/// <summary>Détection automatique d'une nouvelle année EduPage lors de la synchronisation.</summary>
[Collection(EduPageCollection.Name)]
public sealed class AcademicYearDetectionTests(EduPageApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _adminToken = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _adminToken = (await _api.LoginAdminAsync()).AccessToken;
        Assert.Equal(HttpStatusCode.OK, (await SyncAsync()).StatusCode); // état de départ : année 2026
        await factory.RefreshGroupIdsAsync();
    }

    public async ValueTask DisposeAsync()
    {
        // Retour à l'année 2026 pour les autres tests (une année plus ANCIENNE ne déclenche rien).
        factory.EduPage.Reset();
        await SyncAsync();
        await factory.RefreshGroupIdsAsync();
    }

    private Task<HttpResponseMessage> SyncAsync() =>
        _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _adminToken);

    [Fact]
    public async Task Newer_edupage_year_triggers_new_academic_year_for_all_students()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);
        Assert.False(student.User.MustReselectGroup);

        factory.EduPage.EdupageYear = 2027; // EduPage a basculé sur 2027-2028 (nouveaux identifiants)
        var response = await SyncAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<GroupImportResult>(Json.Options))!;
        Assert.True(result.AcademicYearChanged);
        Assert.Equal(2026, result.PreviousEdupageYear);
        Assert.True(result.StudentsFlaggedForReselection >= 1);

        Assert.True((await _api.GetMeAsync(student)).MustReselectGroup);

        var status = (await (await _api.SendAsync(HttpMethod.Get, "/api/admin/groups/sync-status", accessToken: _adminToken))
            .Content.ReadFromJsonAsync<GroupSyncStatusResponse>(Json.Options))!;
        Assert.True(status.LastRun!.AcademicYearChanged);
        Assert.Equal(2026, status.LastRun.PreviousEdupageYear);

        Assert.Contains(factory.Logs.Entries, l => l.Level == LogLevel.Warning && l.Message.Contains("NOUVELLE ANNÉE UNIVERSITAIRE EduPage détectée (2026 → 2027)"));
    }

    [Fact]
    public async Task Newer_year_blocked_by_the_guard_does_not_trigger_anything()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);

        factory.EduPage.EdupageYear = 2027;
        factory.EduPage.KeepOnlyFirstClasses = 10; // < 50 % : garde-fou
        var response = await SyncAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.False((await _api.GetMeAsync(student)).MustReselectGroup);
    }

    [Fact]
    public async Task Same_year_sync_does_not_trigger_a_new_academic_year()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);

        var result = (await (await SyncAsync()).Content.ReadFromJsonAsync<GroupImportResult>(Json.Options))!;

        Assert.False(result.AcademicYearChanged);
        Assert.False((await _api.GetMeAsync(student)).MustReselectGroup);
    }
}
