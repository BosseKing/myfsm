using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Infrastructure;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Emploi du temps par classe, importé pendant la synchro EduPage (réponse réelle enregistrée :
/// « Semestre I 2026-2027 », validité 13/09/2026 → 31/12/2026, 2 121 séances).
/// </summary>
[Collection(EduPageCollection.Name)]
public sealed class ClassTimetableTests(EduPageApiFactory factory) : IAsyncLifetime
{
    private const int AllSessions = 2121;
    private const string Week = "2026-11-16"; // semaine de cours (lundi)

    private readonly ApiDriver _api = new(factory);
    private string _adminToken = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _adminToken = (await _api.LoginAdminAsync()).AccessToken;
        await SyncAsync(); // emploi du temps complet en vigueur (remplace une éventuelle version forcée)
        var status = await GetAdminStatusAsync();
        if (status.Current!.SessionCount != AllSessions)
        {
            await ForceApplyAsync(status.Rejected!.Id);
        }

        if (status.Current.ParityInverted)
        {
            await _api.SendAsync(HttpMethod.Post, "/api/admin/timetable/week-parity", new SetWeekParityRequest(false), _adminToken);
        }
    }

    public ValueTask DisposeAsync()
    {
        factory.EduPage.Reset();
        return ValueTask.CompletedTask;
    }

    private async Task SyncAsync()
    {
        var response = await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<TimetableAdminStatusResponse> GetAdminStatusAsync() =>
        (await (await _api.SendAsync(HttpMethod.Get, "/api/admin/timetable/status", accessToken: _adminToken))
            .Content.ReadFromJsonAsync<TimetableAdminStatusResponse>(Json.Options))!;

    private async Task<TimetableAdminStatusResponse> ForceApplyAsync(Guid versionId)
    {
        var response = await _api.SendAsync(HttpMethod.Post, $"/api/admin/timetable/versions/{versionId}/apply", accessToken: _adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TimetableAdminStatusResponse>(Json.Options))!;
    }

    private async Task<MyTimetableResponse> GetMineAsync(string token, string? week = Week) =>
        (await (await _api.SendAsync(HttpMethod.Get, "/api/timetable/me" + (week is null ? "" : $"?week={week}"), accessToken: token))
            .Content.ReadFromJsonAsync<MyTimetableResponse>(Json.Options))!;

    private async Task<Guid> GroupIdAsync(string fullName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupsDbContext>();
        return await db.Groups.Where(g => g.FullName == fullName && g.IsActive).Select(g => g.Id).SingleAsync();
    }

    [Fact]
    public async Task Unverified_student_sees_the_week_of_their_class()
    {
        var student = await _api.RegisterAsync(await GroupIdAsync("LSI1ATD3TP6")); // compte non vérifié

        var timetable = await GetMineAsync(student.AccessToken);

        Assert.Equal(MyTimetableStatus.Available, timetable.Status);
        Assert.Equal("LSI1ATD3TP6", timetable.Group!.FullName);
        Assert.Equal(new DateOnly(2026, 11, 16), timetable.Week!.Monday);
        Assert.Equal(new DateOnly(2026, 9, 13), timetable.Timetable!.ValidFrom);
        Assert.Equal(new DateOnly(2026, 12, 31), timetable.Timetable.ValidTo);
        Assert.Equal(6, timetable.Days.Count);
        Assert.Equal(6, timetable.Periods.Count);
        Assert.Equal("08:30", timetable.Periods[0].Start);

        var sessions = timetable.Days.SelectMany(d => d.Sessions).ToList();
        Assert.NotEmpty(sessions);
        Assert.All(sessions, s => Assert.True(s.Weeks == WeekPattern.All || s.Weeks.ToString() == timetable.Week.Parity.ToString()));
        var algebra = sessions.First(s => s.Subject == "Algèbre1" && s.Kind == "CR");
        Assert.True(algebra.SharedWithClasses > 1); // cours magistral commun à plusieurs classes
        Assert.NotEmpty(algebra.Teachers);          // nom affiché (pseudonymisé dans la fixture)
    }

    [Fact]
    public async Task A_lesson_shared_by_several_classes_appears_once_for_each_of_them()
    {
        var first = await _api.RegisterAsync(await GroupIdAsync("LMA1TD1TP1"));
        var second = await _api.RegisterAsync(await GroupIdAsync("LMA1TD2TP4"));

        var a = (await GetMineAsync(first.AccessToken)).Days.SelectMany(d => d.Sessions).ToList();
        var b = (await GetMineAsync(second.AccessToken)).Days.SelectMany(d => d.Sessions).ToList();

        // Même séance (même identifiant), vue depuis deux classes différentes, partagée par 4 classes.
        var shared = a.Where(s => s.SharedWithClasses == 4 && s.Subject.StartsWith("Algèbre génerale", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(shared);
        Assert.All(shared, s => Assert.Contains(b, other => other.Id == s.Id));
    }

    [Fact]
    public async Task Teachers_and_admins_get_not_applicable_instead_of_a_class_prompt()
    {
        var timetable = await GetMineAsync(_adminToken);

        Assert.Equal(MyTimetableStatus.NotApplicable, timetable.Status);
        Assert.Null(timetable.Group);
        Assert.Empty(timetable.Days);
    }

    [Fact]
    public async Task A_week_outside_the_validity_dates_is_out_of_period_with_the_valid_range()
    {
        var student = await _api.RegisterAsync(await GroupIdAsync("LSI1ATD3TP6"));

        var holidays = await GetMineAsync(student.AccessToken, "2027-02-01");

        Assert.Equal(MyTimetableStatus.OutOfPeriod, holidays.Status);
        Assert.Empty(holidays.Days);
        Assert.Equal(new DateOnly(2026, 9, 14), holidays.Timetable!.FirstWeek); // validité au dimanche 13/09
        Assert.Equal(new DateOnly(2026, 12, 28), holidays.Timetable.LastWeek);
    }

    [Fact]
    public async Task Admin_can_invert_the_week_alternation()
    {
        var student = await _api.RegisterAsync(await GroupIdAsync("LSI1ATD3TP6"));
        var before = await GetMineAsync(student.AccessToken);

        var response = await _api.SendAsync(HttpMethod.Post, "/api/admin/timetable/week-parity", new SetWeekParityRequest(true), _adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await GetMineAsync(student.AccessToken);

        Assert.NotEqual(before.Week!.Parity, after.Week!.Parity);
        Assert.Equal(new DateOnly(2026, 9, 14), (await GetAdminStatusAsync()).Current!.WeekAnchor);
    }

    [Fact]
    public async Task Guard_blocks_a_truncated_import_shows_the_figures_and_admin_can_force_it()
    {
        var student = await _api.RegisterAsync(await GroupIdAsync("LSI1ATD3TP6"));
        var sessionsBefore = (await GetMineAsync(student.AccessToken)).Days.Sum(d => d.Sessions.Count);

        // EduPage renvoie un emploi du temps tronqué (moins de la moitié des séances) : bloqué.
        factory.EduPage.KeepOnlyFirstCards = 300;
        await SyncAsync();

        var status = await GetAdminStatusAsync();
        Assert.Equal(AllSessions, status.Current!.SessionCount); // version en vigueur inchangée
        var rejected = status.Rejected!;
        Assert.Equal(300, rejected.SessionCount);                // chiffre « après »
        Assert.Equal(AllSessions, rejected.PreviousSessionCount); // chiffre « avant »
        Assert.Contains("baisse", rejected.RejectionReason);
        Assert.Equal(sessionsBefore, (await GetMineAsync(student.AccessToken)).Days.Sum(d => d.Sessions.Count));

        // Une nouvelle synchro identique ne duplique pas l'import bloqué.
        await SyncAsync();
        Assert.Equal(rejected.Id, (await GetAdminStatusAsync()).Rejected!.Id);

        // L'admin force l'application : la version tronquée est en vigueur, le cache est invalidé.
        var forced = await ForceApplyAsync(rejected.Id);
        Assert.Equal(300, forced.Current!.SessionCount);
        Assert.True(forced.Current.ForcedByAdmin);
        Assert.Null(forced.Rejected);
        Assert.NotEqual(sessionsBefore, (await GetMineAsync(student.AccessToken)).Days.Sum(d => d.Sessions.Count));

        // Déjà appliqué : 404.
        var again = await _api.SendAsync(HttpMethod.Post, $"/api/admin/timetable/versions/{rejected.Id}/apply", accessToken: _adminToken);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }
}
