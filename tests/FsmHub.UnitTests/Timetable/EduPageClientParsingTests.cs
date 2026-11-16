using System.Text.Json;
using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;

namespace FsmHub.UnitTests.Timetable;

public sealed class EduPageClientParsingTests
{
    [Fact]
    public void Parses_the_published_timetables()
    {
        using var json = Fixtures.Load(Fixtures.Viewer);
        var timetables = EduPageClient.ParseTimetables(json.RootElement);

        Assert.Equal(9, timetables.Count);
        var visible = Assert.Single(timetables, t => !t.Hidden);
        Assert.Equal("20", visible.Number);
        Assert.Equal(2026, visible.Year);
        Assert.Equal(new DateOnly(2026, 9, 13), visible.DateFrom);
    }

    [Fact]
    public void Parses_classes_and_year_from_timetable_data()
    {
        using var json = Fixtures.Load(Fixtures.Timetable20);
        var data = EduPageClient.ParseTimetableData("20", json.RootElement);

        Assert.Equal(2026, data.Year);
        Assert.Equal(199, data.Classes.Count);
        var master = Assert.Single(data.Classes, c => c.Id == "-951");
        Assert.Equal("MPISI1-TD1-TP1", master.Short);
        Assert.StartsWith("1ère Année Mastère", master.Name);
    }

    [Fact]
    public void Exposes_other_tables_for_the_next_step()
    {
        using var json = Fixtures.Load(Fixtures.Timetable20);
        var data = EduPageClient.ParseTimetableData("20", json.RootElement);

        Assert.True(data.HasTable(EduPageTables.Classrooms));
        Assert.True(data.HasTable(EduPageTables.Periods));
        Assert.Equal(6, data.GetRows<JsonElement>(EduPageTables.Periods).Count);
        Assert.Empty(data.GetRows<JsonElement>(EduPageTables.Cards)); // retirée de la fixture
    }

    [Theory]
    [InlineData("""{"e":"Error: 9906805036","em":"undefined"}""")]
    [InlineData("""{"r":{"rights":{},"error":"Timetable does not exists"}}""")]
    [InlineData("""{"unexpected":true}""")]
    public void Edupage_errors_are_reported(string body)
    {
        using var json = JsonDocument.Parse(body);
        Assert.Throws<EduPageException>(() => EduPageClient.ParseTimetableData("999", json.RootElement));
    }
}

public sealed class TimetableSchedulingTests
{
    private static EduPageTimetableInfo Tt(string n, string from, bool hidden = false) =>
        new(n, 2026, n, DateOnly.Parse(from), hidden);

    [Fact]
    public void Picks_the_most_recent_visible_timetable_already_started()
    {
        var selected = TimetableSelector.SelectCurrent(
            [Tt("17", "2025-09-12"), Tt("18", "2026-01-16"), Tt("20", "2026-09-13"), Tt("21", "2027-01-15", hidden: true)],
            new DateOnly(2026, 11, 16));

        Assert.Equal("20", selected!.Number);
    }

    [Fact]
    public void Before_the_start_date_picks_the_next_visible_timetable()
    {
        var selected = TimetableSelector.SelectCurrent([Tt("18", "2026-01-16", hidden: true), Tt("20", "2026-09-13")], new DateOnly(2026, 8, 20));

        Assert.Equal("20", selected!.Number);
    }

    [Fact]
    public void No_visible_timetable_returns_null()
    {
        Assert.Null(TimetableSelector.SelectCurrent([Tt("18", "2026-01-16", hidden: true)], new DateOnly(2026, 11, 16)));
    }

    [Theory]
    [InlineData("2026-11-16", 2026)]
    [InlineData("2027-03-01", 2026)]
    [InlineData("2026-08-01", 2026)]
    [InlineData("2026-07-31", 2025)]
    public void School_year_switches_in_august(string date, int expected) =>
        Assert.Equal(expected, SchoolYear.Of(DateOnly.Parse(date)));

    [Fact]
    public void Next_run_is_today_if_the_time_is_still_ahead_in_tunis()
    {
        var tunis = TimeZoneInfo.FindSystemTimeZoneById("Africa/Tunis"); // UTC+1, pas d'heure d'été
        var now = new DateTimeOffset(2026, 11, 16, 1, 0, 0, TimeSpan.Zero); // 02:00 à Tunis

        var next = DailySchedule.NextOccurrence(now, new TimeOnly(3, 30), tunis);

        Assert.Equal(new DateTimeOffset(2026, 11, 16, 2, 30, 0, TimeSpan.Zero), next);
    }

    [Fact]
    public void Next_run_is_tomorrow_once_the_time_has_passed()
    {
        var tunis = TimeZoneInfo.FindSystemTimeZoneById("Africa/Tunis");
        var now = new DateTimeOffset(2026, 11, 16, 2, 30, 0, TimeSpan.Zero); // exactement 03:30 à Tunis

        var next = DailySchedule.NextOccurrence(now, new TimeOnly(3, 30), tunis);

        Assert.Equal(new DateTimeOffset(2026, 11, 17, 2, 30, 0, TimeSpan.Zero), next);
    }
}
