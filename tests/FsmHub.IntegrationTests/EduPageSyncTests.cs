using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>Synchronisation des classes depuis EduPage (client simulé avec les réponses réelles enregistrées).</summary>
[Collection(EduPageCollection.Name)]
public sealed class EduPageSyncTests(EduPageApiFactory factory) : IAsyncLifetime
{
    /// <summary>199 classes EduPage, dont RECHERCHE exclue de l'arbre.</summary>
    private const int VisibleInTree = 198;

    private readonly ApiDriver _api = new(factory);
    private string _adminToken = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _adminToken = (await _api.LoginAdminAsync()).AccessToken;

        // État de départ commun : les 199 classes réelles importées (idempotent).
        var response = await SyncFromEduPageAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public ValueTask DisposeAsync()
    {
        factory.EduPage.Reset();
        return ValueTask.CompletedTask;
    }

    private Task<HttpResponseMessage> SyncFromEduPageAsync() =>
        _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _adminToken);

    private async Task<GroupTreeResponse> GetTreeAsync() =>
        (await (await _api.SendAsync(HttpMethod.Get, "/api/groups/tree")).Content.ReadFromJsonAsync<GroupTreeResponse>(Json.Options))!;

    private static int CountActive(GroupTreeResponse tree) =>
        tree.Programs.SelectMany(p => p.Levels).SelectMany(l => l.Tds).Sum(t => t.Tps.Count) + tree.Unclassified.Count;

    private async Task<GroupSyncStatusResponse> GetStatusAsync() =>
        (await (await _api.SendAsync(HttpMethod.Get, "/api/admin/groups/sync-status", accessToken: _adminToken))
            .Content.ReadFromJsonAsync<GroupSyncStatusResponse>(Json.Options))!;

    [Fact]
    public async Task Real_edupage_classes_are_imported_and_organised()
    {
        var tree = await GetTreeAsync();

        Assert.Equal(VisibleInTree, CountActive(tree));
        Assert.Empty(tree.Unclassified); // RECHERCHE est exclue (Groups:ExcludedNames)
        var mpsd1 = tree.Programs.Single(p => p.Program == "MPSD").Levels.Single(l => l.Level == 1);
        Assert.Equal(["info", "maths"], mpsd1.Tds.Select(t => t.Section));

        var leea1 = tree.Programs.Single(p => p.Program == "LEEA").Levels.Single(l => l.Level == 1);
        Assert.Equal(Enumerable.Range(1, 9).Cast<int?>(), leea1.Tds.Select(t => t.Td));
        Assert.Equal("C", leea1.Tds.Single(t => t.Td == 9).Section);

        var master = tree.Programs.Single(p => p.Program == "MPISI").Levels.Single(l => l.Level == 1).Tds.Single().Tps.First();
        Assert.Equal("MPISI1-TD1-TP1", master.FullName);
        Assert.StartsWith("1ère Année Mastère", master.DisplayName);

        var status = await GetStatusAsync();
        Assert.True(status.LastSuccessfulRun!.Succeeded);
        Assert.Equal(199, status.LastSuccessfulRun.Received);
    }

    [Fact]
    public async Task Second_sync_with_the_same_data_changes_nothing()
    {
        var response = await SyncFromEduPageAsync();
        var result = (await response.Content.ReadFromJsonAsync<GroupImportResult>(Json.Options))!;

        Assert.True(result.Succeeded);
        Assert.Equal((0, 0, 0, 199), (result.Created, result.Deactivated, result.Reactivated, result.Unchanged));
    }

    [Theory]
    [InlineData(0)]    // aucune classe
    [InlineData(10)]   // < 50 % des 199 classes actives
    [InlineData(99)]   // 99 < 99,5
    public async Task Guard_blocks_empty_or_too_short_lists_and_keeps_previous_state(int classes)
    {
        var before = await GetStatusAsync();
        factory.EduPage.KeepOnlyFirstClasses = classes;

        var response = await SyncFromEduPageAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
        Assert.Equal("sync_guard_triggered", problem!.Extensions["code"]!.ToString());

        Assert.Equal(VisibleInTree, CountActive(await GetTreeAsync())); // aucune désactivation

        var status = await GetStatusAsync();
        Assert.False(status.LastRun!.Succeeded);
        Assert.True(status.LastRun.GuardTriggered);
        Assert.Equal(classes, status.LastRun.Received);
        Assert.Equal(before.LastSuccessfulRun!.RunId, status.LastSuccessfulRun!.RunId);
        Assert.Contains(factory.Logs.Entries, l => l.Level == Microsoft.Extensions.Logging.LogLevel.Error && l.Message.Contains("garde-fou"));
    }

    [Fact]
    public async Task Half_of_the_classes_is_still_accepted()
    {
        factory.EduPage.KeepOnlyFirstClasses = 100; // 100 ≥ 99,5

        var response = await SyncFromEduPageAsync();
        var result = (await response.Content.ReadFromJsonAsync<GroupImportResult>(Json.Options))!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(99, result.Deactivated);

        // Les classes reviennent à la synchronisation suivante (réactivées, mêmes identifiants).
        factory.EduPage.Reset();
        var back = (await (await SyncFromEduPageAsync()).Content.ReadFromJsonAsync<GroupImportResult>(Json.Options))!;
        Assert.Equal(99, back.Reactivated);
    }

    [Fact]
    public async Task Edupage_failure_is_recorded_and_changes_nothing()
    {
        factory.EduPage.Fail = true;

        var response = await SyncFromEduPageAsync();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(VisibleInTree, CountActive(await GetTreeAsync()));
        var status = await GetStatusAsync();
        Assert.False(status.LastRun!.Succeeded);
        Assert.False(status.LastRun.GuardTriggered);
        Assert.Contains("injoignable", status.LastRun.Error);
        Assert.True(status.LastSuccessfulRun!.Succeeded);
    }

    [Fact]
    public async Task Guard_also_protects_the_manual_sync_endpoint()
    {
        var response = await _api.SendAsync(HttpMethod.Post, "/api/admin/groups/sync",
            new GroupSyncRequest([new GroupSyncItem("x", "LEEA1TD1TP1")]), _adminToken);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(VisibleInTree, CountActive(await GetTreeAsync()));
    }

    [Fact]
    public async Task Sync_history_is_admin_only()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.SendAsync(HttpMethod.Get, "/api/admin/groups/sync-status")).StatusCode);

        var runs = await _api.SendAsync(HttpMethod.Get, "/api/admin/groups/sync-runs?limit=5", accessToken: _adminToken);
        Assert.Equal(HttpStatusCode.OK, runs.StatusCode);
        var list = (await runs.Content.ReadFromJsonAsync<List<GroupImportResult>>(Json.Options))!;
        Assert.InRange(list.Count, 1, 5);
    }

    [Fact]
    public async Task Excluded_class_is_kept_in_database_but_cannot_be_chosen()
    {
        Guid rechercheId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FsmHub.Modules.Groups.Infrastructure.GroupsDbContext>();
            var recherche = await db.Groups.SingleAsync(g => g.FullName == "RECHERCHE" && g.IsActive);
            rechercheId = recherche.Id;
        }

        var response = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
            new FsmHub.Modules.Identity.Application.RegisterRequest(
                "Sami", "Trabelsi", ApiDriver.UniqueEmail(), "MotDePasse-123", "MotDePasse-123", rechercheId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
        Assert.Equal("invalid_group", problem!.Extensions["code"]!.ToString());
    }
}
