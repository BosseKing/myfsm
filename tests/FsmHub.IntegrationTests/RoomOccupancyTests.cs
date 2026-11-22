using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using Microsoft.AspNetCore.Mvc;

namespace FsmHub.IntegrationTests;

/// <summary>Flag désactivé (défaut en production) : toutes les routes des salles répondent 404.</summary>
[Collection(EduPageCollection.Name)]
public sealed class RoomOccupancyDisabledTests(EduPageApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public async Task Room_endpoints_are_disabled_by_default()
    {
        var admin = await _api.LoginAdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: admin.AccessToken)).StatusCode);

        foreach (var url in new[] { "/api/rooms/now", "/api/rooms/search?date=2026-11-19&from=2", "/api/rooms/201-m", "/api/admin/rooms" })
        {
            var response = await _api.SendAsync(HttpMethod.Get, url, accessToken: admin.AccessToken);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
            Assert.Equal("feature_disabled", problem!.Extensions["code"]!.ToString());
        }

        // Recherche globale : aucune salle tant que le flag est désactivé.
        var search = await _api.SendAsync(HttpMethod.Post, "/api/search", new FsmHub.Modules.Search.Application.SearchQueryRequest("201", null, null), admin.AccessToken);
        var body = (await search.Content.ReadFromJsonAsync<FsmHub.Modules.Search.Application.SearchResponse>(Json.Options))!;
        Assert.DoesNotContain(body.Groups, g => g.Type == FsmHub.SharedKernel.Search.SearchType.Salles);
    }
}

/// <summary>Flag activé : salles libres calculées à partir des séances de l'emploi du temps en vigueur.</summary>
[Collection(RoomOccupancyCollection.Name)]
public sealed class RoomOccupancyEnabledTests(RoomOccupancyApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    // Jeudi 19/11/2026 (validité 13/09 → 31/12/2026). La salle « 201-M » a cours le jeudi au créneau 2, semaines A et B.
    private const string Thursday = "2026-11-19";

    private async Task<TestSession> SyncedAdminAsync()
    {
        var admin = await _api.LoginAdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: admin.AccessToken)).StatusCode);
        return admin;
    }

    private async Task<T> GetAsync<T>(string url, string token)
    {
        var response = await _api.SendAsync(HttpMethod.Get, url, accessToken: token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    [Fact]
    public async Task Free_rooms_follow_the_timetable_for_one_or_several_consecutive_periods()
    {
        var admin = await SyncedAdminAsync();
        var rooms = await GetAsync<List<AdminRoomDto>>("/api/admin/rooms", admin.AccessToken);
        Assert.Equal(130, rooms.Count); // toutes les salles EduPage, même jamais utilisées
        Assert.Contains(rooms, r => r.Name == "114 PHYSIQUE" && r.SessionsPerWeek == 0);
        // Nom court EduPage « 214 CHI » (celui des séances) : clé ; nom long « 214 CH I » : affichage. Ses cours sont comptés.
        Assert.Contains(rooms, r => r.Key == "214-chi" && r.Name == "214 CH I" && r.SessionsPerWeek > 0);

        var p2 = await GetAsync<RoomsSearchResponse>($"/api/rooms/search?date={Thursday}&from=2", admin.AccessToken);
        Assert.Equal(RoomDayStatus.Open, p2.Status);
        Assert.Equal("10:15", p2.Periods.Single().Start);
        Assert.DoesNotContain(p2.Rooms, r => r.Room.Key == "201-m");
        Assert.Contains(p2.Rooms, r => r.Room.Key == "114-physique");

        // Créneaux 3 à 4 : chaque salle proposée est libre sur les deux.
        var range = await GetAsync<RoomsSearchResponse>($"/api/rooms/search?date={Thursday}&from=3&to=4", admin.AccessToken);
        Assert.Equal(2, range.Periods.Count);
        Assert.True(range.Rooms.Count < rooms.Count);

        // Dimanche et hors validité : jamais de liste de salles « libres ».
        var sunday = await GetAsync<RoomsSearchResponse>("/api/rooms/search?date=2026-11-22&from=2", admin.AccessToken);
        Assert.Equal(RoomDayStatus.NoClassDay, sunday.Status);
        Assert.Empty(sunday.Rooms);
        var holidays = await GetAsync<RoomsSearchResponse>("/api/rooms/search?date=2027-01-14&from=2", admin.AccessToken);
        Assert.Equal(RoomDayStatus.OutOfPeriod, holidays.Status);
        Assert.Empty(holidays.Rooms);

        // Détail : la séance du jeudi, avec les noms des classes.
        var detail = await GetAsync<RoomDetailResponse>($"/api/rooms/201-m?week={Thursday}", admin.AccessToken);
        var thursday = detail.Days.Single(d => d.Date == new DateOnly(2026, 11, 19));
        Assert.Contains(thursday.Sessions, s => s.StartPeriod <= 2 && s.EndPeriod >= 2 && s.Classes.Count > 0);

        // « Trouver une salle » : le catalogue complet est fourni avec les filtres.
        var filters = await GetAsync<RoomFiltersResponse>("/api/rooms/filters", admin.AccessToken);
        Assert.Contains(filters.Rooms, r => r.Key == "201-m");
        Assert.Equal(filters.Rooms.Count, filters.Rooms.Select(r => r.Key).Distinct().Count());
    }

    [Fact]
    public async Task A_new_year_with_new_edupage_ids_keeps_favorites_and_admin_corrections()
    {
        var admin = await SyncedAdminAsync();
        await factory.RefreshGroupIdsAsync();
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);

        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Put, "/api/admin/rooms/a-1",
            new UpdateRoomRequest("Amphithéâtres", RoomType.Amphi, 0, 220, false), admin.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Put, "/api/rooms/a-1/favorite", accessToken: student.AccessToken)).StatusCode);
        var before = (await GetAsync<List<AdminRoomDto>>("/api/admin/rooms", admin.AccessToken)).Single(r => r.Key == "a-1");

        // Nouvelle année : EduPage renumérote toutes les salles.
        factory.EduPage.MutateClassrooms = rows =>
        {
            foreach (var row in rows) row!["id"] = "N" + (string)row["id"]!;
        };
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: admin.AccessToken)).StatusCode);
        }
        finally
        {
            factory.EduPage.MutateClassrooms = null;
        }

        var rooms = await GetAsync<List<AdminRoomDto>>("/api/admin/rooms", admin.AccessToken);
        Assert.Equal(130, rooms.Count); // aucune salle dupliquée
        var after = rooms.Single(r => r.Key == "a-1");
        Assert.Equal("N" + before.EdupageId, after.EdupageId);
        Assert.Equal(("Amphithéâtres", RoomType.Amphi, 0, 220), (after.Building, after.Type, after.Floor, after.Capacity));
        Assert.True((await GetAsync<RoomDetailResponse>("/api/rooms/a-1", student.AccessToken)).IsFavorite);
        Assert.Equal(220, (await GetAsync<RoomDetailResponse>("/api/rooms/a-1", student.AccessToken)).Room.Capacity);

        // Revenir aux valeurs déduites : la capacité reste.
        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Post, "/api/admin/rooms/a-1/reset", accessToken: admin.AccessToken)).StatusCode);
        var reset = (await GetAsync<List<AdminRoomDto>>("/api/admin/rooms", admin.AccessToken)).Single(r => r.Key == "a-1");
        Assert.Null(reset.Building);
        Assert.Equal(220, reset.Capacity);
    }

    [Fact]
    public async Task Days_without_classes_apply_to_rooms_and_to_the_class_timetable()
    {
        var admin = await SyncedAdminAsync();
        await factory.RefreshGroupIdsAsync();
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);

        var created = await _api.SendAsync(HttpMethod.Post, "/api/admin/timetable/closures",
            new ClosureRequest("Semaine d'examens", new DateOnly(2026, 11, 18), new DateOnly(2026, 11, 20)), admin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var closure = (await created.Content.ReadFromJsonAsync<ClosureDto>(Json.Options))!;
        try
        {
            var search = await GetAsync<RoomsSearchResponse>($"/api/rooms/search?date={Thursday}&from=2", student.AccessToken);
            Assert.Equal(RoomDayStatus.Closed, search.Status);
            Assert.Equal("Semaine d'examens", search.ClosureLabel);
            Assert.Empty(search.Rooms);

            var week = await GetAsync<MyTimetableResponse>($"/api/timetable/me?week={Thursday}", student.AccessToken);
            var thursday = week.Days.Single(d => d.Date == new DateOnly(2026, 11, 19));
            Assert.Equal("Semaine d'examens", thursday.Closure);
            Assert.False(thursday.InPeriod);
            Assert.Empty(thursday.Sessions);
            Assert.Null(week.Days.Single(d => d.Date == new DateOnly(2026, 11, 17)).Closure); // mardi : cours normaux
        }
        finally
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Delete, $"/api/admin/timetable/closures/{closure.Id}", accessToken: admin.AccessToken)).StatusCode);
        }

        var invalid = await _api.SendAsync(HttpMethod.Post, "/api/admin/timetable/closures",
            new ClosureRequest("À l'envers", new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 18)), admin.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Rooms_are_found_by_the_global_search_even_by_unverified_students()
    {
        await SyncedAdminAsync();
        await factory.RefreshGroupIdsAsync();
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]); // non vérifié
        foreach (var q in new[] { "201", "201 m", "201-M" })
        {
            var response = await _api.SendAsync(HttpMethod.Post, "/api/search/suggest", new FsmHub.Modules.Search.Application.SuggestRequest(q), student.AccessToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var body = (await response.Content.ReadFromJsonAsync<FsmHub.Modules.Search.Application.SearchResponse>(Json.Options))!;
            Assert.True(body.Limited);
            var rooms = body.Groups.Single(g => g.Type == FsmHub.SharedKernel.Search.SearchType.Salles).Items;
            Assert.Contains(rooms, r => r.Id == "201-m" && r.Url == "/salles/201-m");
        }
    }

    [Fact]
    public async Task Unverified_students_can_view_and_pin_rooms_but_not_report_them()
    {
        await SyncedAdminAsync();
        await factory.RefreshGroupIdsAsync();
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);
        Assert.False(student.User.IsVerified);

        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Get, "/api/rooms/now", accessToken: student.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Get, $"/api/rooms/search?date={Thursday}&from=1", accessToken: student.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Put, "/api/rooms/102/favorite", accessToken: student.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.SendAsync(HttpMethod.Post, "/api/rooms/102/report", accessToken: student.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _api.SendAsync(HttpMethod.Get, "/api/rooms/salle-inconnue", accessToken: student.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.SendAsync(HttpMethod.Get, "/api/admin/rooms", accessToken: student.AccessToken)).StatusCode);
    }
}
