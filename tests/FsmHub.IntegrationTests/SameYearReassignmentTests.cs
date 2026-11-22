using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Contracts;
using Microsoft.Extensions.Logging;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Même année EduPage (ex : passage S1 → S2) : une classe disparaît. Si une nouvelle classe porte le même
/// nom normalisé, ses étudiants y sont rattachés ; sinon, seuls eux doivent rechoisir leur classe.
/// </summary>
[Collection(EduPageCollection.Name)]
public sealed class SameYearReassignmentTests(EduPageApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _adminToken = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _adminToken = (await _api.LoginAdminAsync()).AccessToken;
        Assert.Equal(HttpStatusCode.OK, (await SyncAsync()).StatusCode);
        await factory.RefreshGroupIdsAsync();
    }

    public async ValueTask DisposeAsync()
    {
        factory.EduPage.Reset();
        await SyncAsync(); // l'état d'origine revient (et les étudiants sont rattachés en retour)
        await factory.RefreshGroupIdsAsync();
    }

    private async Task<GroupImportResult> SyncAndReadAsync()
    {
        var response = await SyncAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<GroupImportResult>(Json.Options))!;
    }

    private Task<HttpResponseMessage> SyncAsync() =>
        _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _adminToken);

    private static JsonNode Row(JsonArray rows, string shortName) => rows.First(r => (string?)r!["short"] == shortName)!;

    [Fact]
    public async Task Students_follow_a_class_recreated_with_the_same_name()
    {
        var oldGroupId = factory.GroupIds["MPISI1-TD1-TP1"];
        var moved = await _api.RegisterAsync(oldGroupId);
        var untouched = await _api.RegisterAsync(factory.GroupIds["MPITC1"]);

        // S2 : EduPage supprime la classe « -951 » et la recrée sous un nouvel identifiant, même nom.
        factory.EduPage.MutateClasses = rows => Row(rows, "MPISI1-TD1-TP1")["id"] = "-99941";
        var result = await SyncAndReadAsync();

        Assert.False(result.AcademicYearChanged);
        Assert.Equal((1, 1), (result.Created, result.Deactivated));
        Assert.True(result.StudentsReassigned >= 1); // base partagée : d'autres tests peuvent avoir des étudiants ici
        Assert.Equal(0, result.StudentsFlaggedForReselection);
        Assert.Contains(result.ReassignedGroups!, g => g.StartsWith("MPISI1-TD1-TP1 (") && g.Contains(" → MPISI1-TD1-TP1 ("));

        var me = await _api.GetMeAsync(moved);
        Assert.Equal("MPISI1-TD1-TP1", me.Group!.FullName);
        Assert.NotEqual(oldGroupId, me.Group.Id);
        Assert.False(me.MustReselectGroup);
        Assert.True(me.CanChangeGroup); // le changement mensuel n'est pas consommé

        Assert.False((await _api.GetMeAsync(untouched)).MustReselectGroup);
        Assert.Contains(factory.Logs.Entries, l => l.Message.StartsWith("Rattachement automatique : ") && l.Message.Contains(" étudiant(s) de MPISI1-TD1-TP1") && l.Message.Contains(moved.User.Id.ToString()));
    }

    [Fact]
    public async Task Only_students_of_a_class_removed_without_replacement_must_reselect()
    {
        var orphan = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);
        var neighbour = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP2"]);

        factory.EduPage.MutateClasses = rows => rows.Remove(Row(rows, "LEEA1ATD1TP1"));
        var result = await SyncAndReadAsync();

        Assert.Equal(1, result.Deactivated);
        Assert.Equal(0, result.StudentsReassigned);
        Assert.True(result.StudentsFlaggedForReselection >= 1);
        Assert.Contains(result.GroupsWithoutReplacement!, g => g.StartsWith("LEEA1ATD1TP1 ("));

        Assert.True((await _api.GetMeAsync(orphan)).MustReselectGroup);
        Assert.False((await _api.GetMeAsync(neighbour)).MustReselectGroup);
        Assert.Contains(factory.Logs.Entries, l => l.Level == LogLevel.Warning
            && l.Message.Contains("LEEA1ATD1TP1") && l.Message.Contains("doivent rechoisir leur classe"));
    }

    [Fact]
    public async Task Ambiguous_replacement_is_not_guessed()
    {
        var student = await _api.RegisterAsync(factory.GroupIds["MPISI1-TD1-TP1"]);

        factory.EduPage.MutateClasses = rows =>
        {
            var original = Row(rows, "MPISI1-TD1-TP1");
            var copy = original.DeepClone();
            original["id"] = "-99951";
            copy["id"] = "-99952";
            copy["short"] = "MPISI1 TD1 TP1"; // même nom normalisé
            rows.Add(copy);
        };
        var result = await SyncAndReadAsync();

        Assert.Equal(0, result.StudentsReassigned);
        Assert.True(result.StudentsFlaggedForReselection >= 1);
        Assert.True((await _api.GetMeAsync(student)).MustReselectGroup);
    }
}
