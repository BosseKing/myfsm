using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Timetable.Application;
using Microsoft.AspNetCore.Mvc;

namespace FsmHub.IntegrationTests;

/// <summary>Flag désactivé (défaut) : les routes répondent 404 et rien n'est stocké.</summary>
[Collection(EduPageCollection.Name)]
public sealed class RoomOccupancyDisabledTests(EduPageApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public async Task Room_endpoints_are_disabled_by_default()
    {
        var admin = await _api.LoginAdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: admin.AccessToken)).StatusCode);

        var response = await _api.SendAsync(HttpMethod.Get, "/api/rooms/free?day=0&period=1", accessToken: admin.AccessToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json.Options);
        Assert.Equal("feature_disabled", problem!.Extensions["code"]!.ToString());
    }
}

/// <summary>Flag activé : l'occupation est capturée lors de la synchronisation EduPage.</summary>
[Collection(RoomOccupancyCollection.Name)]
public sealed class RoomOccupancyEnabledTests(RoomOccupancyApiFactory factory)
{
    private readonly ApiDriver _api = new(factory);

    [Fact]
    public async Task Free_rooms_are_computed_from_the_nightly_snapshot()
    {
        var admin = await _api.LoginAdminAsync();

        // Pas encore de synchronisation : pas de données.
        var before = await _api.SendAsync(HttpMethod.Get, "/api/rooms", accessToken: admin.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, before.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: admin.AccessToken)).StatusCode);

        var rooms = (await (await _api.SendAsync(HttpMethod.Get, "/api/rooms", accessToken: admin.AccessToken))
            .Content.ReadFromJsonAsync<RoomsResponse>(Json.Options))!;
        Assert.Equal(130, rooms.Rooms.Count);
        Assert.Equal("20", rooms.TimetableNumber);

        // Card réelle : jeudi (3), période 2, salle -21, semaines A et B.
        var free = await _api.SendAsync(HttpMethod.Get, "/api/rooms/free?day=3&period=2", accessToken: admin.AccessToken);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        var result = (await free.Content.ReadFromJsonAsync<FreeRoomsResponse>(Json.Options))!;
        Assert.Equal("Jeudi", result.DayName);
        Assert.Equal(new TimeOnly(10, 15), result.Start);
        Assert.NotEmpty(result.Rooms);
        Assert.DoesNotContain(result.Rooms, r => r.Id == "-21");

        var invalid = await _api.SendAsync(HttpMethod.Get, "/api/rooms/free?day=9&period=1", accessToken: admin.AccessToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Unverified_students_can_view_free_rooms()
    {
        var admin = await _api.LoginAdminAsync();
        await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: admin.AccessToken);
        await factory.RefreshGroupIdsAsync();

        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1ATD1TP1"]);
        Assert.False(student.User.IsVerified);

        var free = await _api.SendAsync(HttpMethod.Get, "/api/rooms/free?day=0&period=1&week=1", accessToken: student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
    }
}
