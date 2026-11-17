using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.IntegrationTests;

/// <summary>
/// L'emploi du temps est toujours disponible : sur une base neuve, sans synchro nocturne ni action de
/// l'admin, il est récupéré automatiquement sur EduPage dès le démarrage.
/// </summary>
[Collection(CatchUpCollection.Name)]
public sealed class TimetableCatchUpTests(CatchUpApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public async Task Empty_database_fetches_the_timetable_on_its_own()
    {
        // Les classes et l'emploi du temps arrivent tout seuls (synchro nocturne désactivée, aucun admin).
        var tree = await EventuallyAsync(async () =>
        {
            var t = await (await _api.SendAsync(HttpMethod.Get, "/api/groups/tree")).Content.ReadFromJsonAsync<GroupTreeResponse>(Json.Options);
            return t!.Programs.Count > 0 ? t : null;
        });

        var groupId = tree.Programs.Single(p => p.Program == "LSI").Levels.First().Tds.First().Tps.First().GroupId;
        var student = await _api.RegisterAsync(groupId);

        var timetable = await EventuallyAsync(async () =>
        {
            var t = await (await _api.SendAsync(HttpMethod.Get, "/api/timetable/me?week=2026-11-16", accessToken: student.AccessToken))
                .Content.ReadFromJsonAsync<MyTimetableResponse>(Json.Options);
            return t!.Status == MyTimetableStatus.Available ? t : null;
        });

        Assert.NotEmpty(timetable.Days.SelectMany(d => d.Sessions));
        Assert.False(timetable.SyncInProgress);
        Assert.False(timetable.AutoFetchStopped);

        // Côté admin : récupération automatique active, au repos (emploi du temps présent), sans échec.
        var admin = await _api.LoginAdminAsync();
        var status = (await (await _api.SendAsync(HttpMethod.Get, "/api/admin/timetable/status", accessToken: admin.AccessToken))
            .Content.ReadFromJsonAsync<TimetableAdminStatusResponse>(Json.Options))!;
        Assert.True(status.AutoFetch.Enabled);
        Assert.Equal(AutoFetchState.Idle, status.AutoFetch.State);
        Assert.Equal(0, status.AutoFetch.ConsecutiveFailures);
        Assert.NotNull(status.AutoFetch.LastAttemptAt);
    }

    private static async Task<T> EventuallyAsync<T>(Func<Task<T?>> probe) where T : class
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            if (await probe() is { } value)
            {
                return value;
            }

            Assert.True(DateTime.UtcNow < deadline, "Emploi du temps toujours indisponible après 60 s.");
            await Task.Delay(500);
        }
    }
}
