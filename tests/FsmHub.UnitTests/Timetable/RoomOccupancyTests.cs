using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;

namespace FsmHub.UnitTests.Timetable;

public sealed class RoomOccupancyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 2, 30, 0, TimeSpan.Zero);

    private static RoomOccupancySnapshot BuildFromFixture()
    {
        using var json = Fixtures.Load(Fixtures.Timetable20);
        return RoomOccupancyBuilder.Build(EduPageClient.ParseTimetableData("20", json.RootElement), Now);
    }

    [Fact]
    public void Builds_rooms_periods_days_and_weeks_from_real_data()
    {
        var snapshot = BuildFromFixture();

        Assert.Equal(130, snapshot.Rooms.Count);
        Assert.Equal(new PeriodInfo(1, new TimeOnly(8, 30), new TimeOnly(10, 0)), snapshot.Periods[0]);
        Assert.Equal(6, snapshot.Periods.Count);
        Assert.Equal(["Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi"], snapshot.Days.Select(d => d.Name));
        Assert.Equal(["Semaine A", "Semaine B"], snapshot.Weeks.Select(w => w.Name));
        Assert.True(snapshot.Slots.Count > 2063); // 2063 créneaux avec salle, ceux de 2 périodes comptent double
    }

    [Fact]
    public void Real_card_makes_its_room_busy()
    {
        // Fixture : card *1 → cours *1, période 2, jeudi (« 000100 »), semaines A et B, salle -21.
        var snapshot = BuildFromFixture();

        Assert.DoesNotContain(RoomAvailability.FreeRooms(snapshot, day: 3, period: 2), r => r.Id == "-21");
        Assert.Contains(snapshot.Slots, s => s.RoomId == "-21" && s.Day == 3 && s.Period == 2 && s.Weeks == "11");
    }

    private static RoomOccupancySnapshot Snapshot(params RoomSlot[] slots) =>
        new(2026, "20", Now,
            [new RoomInfo("r1", "101"), new RoomInfo("r2", "102")],
            [new PeriodInfo(1, new TimeOnly(8, 30), new TimeOnly(10, 0)), new PeriodInfo(2, new TimeOnly(10, 15), new TimeOnly(11, 45))],
            [new DayInfo(0, "Lundi")],
            [new WeekInfo(0, "Semaine A"), new WeekInfo(1, "Semaine B")],
            slots);

    [Fact]
    public void Room_busy_only_in_week_A_is_free_in_week_B_but_not_free_for_both()
    {
        var snapshot = Snapshot(new RoomSlot("r1", 0, 1, "10"));

        Assert.DoesNotContain(RoomAvailability.FreeRooms(snapshot, 0, 1, week: 0), r => r.Id == "r1");
        Assert.Contains(RoomAvailability.FreeRooms(snapshot, 0, 1, week: 1), r => r.Id == "r1");
        Assert.DoesNotContain(RoomAvailability.FreeRooms(snapshot, 0, 1), r => r.Id == "r1");
        Assert.Equal(["101", "102"], RoomAvailability.FreeRooms(snapshot, 0, 2).Select(r => r.Name));
    }

    [Fact]
    public void Two_period_lessons_occupy_both_periods()
    {
        var data = new EduPageTimetableData("1", 2026, new Dictionary<string, System.Text.Json.JsonElement>
        {
            [EduPageTables.Classrooms] = Json("""[{"id":"r1","name":"101"}]"""),
            [EduPageTables.Lessons] = Json("""[{"id":"L1","durationperiods":2}]"""),
            [EduPageTables.Cards] = Json("""[{"lessonid":"L1","period":"3","days":"100000","weeks":"11","classroomids":["r1"]}]"""),
        });

        var slots = RoomOccupancyBuilder.Build(data, Now).Slots;

        Assert.Equal([3, 4], slots.Select(s => s.Period));
        Assert.All(slots, s => Assert.Equal(0, s.Day));
    }

    private static System.Text.Json.JsonElement Json(string json) => System.Text.Json.JsonDocument.Parse(json).RootElement.Clone();
}
