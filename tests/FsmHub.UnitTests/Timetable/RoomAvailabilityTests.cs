using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.UnitTests.Timetable;

public sealed class RoomAvailabilityTests
{
    // Créneaux de la FSM (jeudi 19/11/2026 : semaine B si l'ancre est le lundi 14/09/2026).
    private static readonly DayPeriod[] Periods =
    [
        new(1, new TimeOnly(8, 30), new TimeOnly(10, 0)),
        new(2, new TimeOnly(10, 15), new TimeOnly(11, 45)),
        new(3, new TimeOnly(12, 0), new TimeOnly(13, 30)),
        new(4, new TimeOnly(13, 45), new TimeOnly(15, 15)),
        new(5, new TimeOnly(15, 30), new TimeOnly(17, 0)),
        new(6, new TimeOnly(17, 15), new TimeOnly(18, 45)),
    ];

    private static readonly DateOnly Thursday = new(2026, 11, 19);
    private static readonly DateOnly From = new(2026, 9, 13), To = new(2026, 12, 31);

    // ---------- Clé stable et règles de déduction ----------

    [Theory]
    [InlineData("INF.301", "inf-301")]
    [InlineData("INF 301", "inf-301")]
    [InlineData("  LABO 1  CH I ", "labo-1-ch-i")]
    [InlineData("Salle: Electronique Numérique", "salle-electronique-numerique")]
    [InlineData("BIB-A4", "bib-a4")]
    public void Room_key_is_the_normalized_name(string name, string key) => Assert.Equal(key, RoomNames.Key(name));

    [Theory]
    [InlineData("A-1", "Amphis", RoomType.Amphi, null)]
    [InlineData("INF.301", "Informatique", RoomType.Labo, 3)]
    [InlineData("214-M", "Bloc M", RoomType.Salle, 2)]
    [InlineData("101 CH I", "Chimie I", RoomType.Salle, 1)]
    [InlineData("LABO ORG1 CH II", "Chimie II", RoomType.Labo, null)]
    [InlineData("203 PHYSIQUE", "Physique", RoomType.Salle, 2)]
    [InlineData("BIB B2", "Bibliothèque", RoomType.Salle, null)]
    [InlineData("408", "Bâtiment principal", RoomType.Salle, 4)]
    public void Building_type_and_floor_are_guessed_from_the_name(string name, string building, RoomType type, int? floor)
    {
        var guess = RoomRules.Guess(name);
        Assert.Equal(building, guess.Building);
        Assert.Equal(type, guess.Type);
        Assert.Equal(floor, guess.Floor);
    }

    // ---------- Occupation ----------

    [Fact]
    public void A_two_period_course_occupies_both_periods()
    {
        var occupancy = RoomAvailability.Occupancy([new RoomUse(1, 2, WeekPattern.All, ["a-3"])], WeekLetter.A);
        Assert.False(RoomAvailability.IsFree(occupancy, "a-3", [1]));
        Assert.False(RoomAvailability.IsFree(occupancy, "a-3", [2]));
        Assert.True(RoomAvailability.IsFree(occupancy, "a-3", [3]));
        Assert.False(RoomAvailability.IsFree(occupancy, "a-3", [2, 3])); // recherche sur plusieurs créneaux
    }

    [Fact]
    public void Week_a_or_b_courses_only_occupy_their_week()
    {
        var uses = new[] { new RoomUse(4, 4, WeekPattern.A, ["inf-306"]) };
        Assert.False(RoomAvailability.IsFree(RoomAvailability.Occupancy(uses, WeekLetter.A), "inf-306", [4]));
        Assert.True(RoomAvailability.IsFree(RoomAvailability.Occupancy(uses, WeekLetter.B), "inf-306", [4]));
    }

    [Fact]
    public void A_course_shared_by_several_classes_is_one_use_and_other_rooms_stay_free()
    {
        // Cours commun à 6 classes : une seule séance en base, une seule salle occupée.
        var occupancy = RoomAvailability.Occupancy([new RoomUse(4, 4, WeekPattern.All, ["a-b"])], WeekLetter.B);
        Assert.Single(occupancy);
        Assert.Equal([4], occupancy["a-b"]);
        Assert.True(RoomAvailability.IsFree(occupancy, "a-c", [4]));
    }

    [Fact]
    public void Free_until_is_the_start_of_the_next_course_or_the_end_of_the_day()
    {
        var occupancy = RoomAvailability.Occupancy([new RoomUse(4, 5, WeekPattern.All, ["102"])], WeekLetter.A);
        Assert.Equal(new TimeOnly(13, 45), RoomAvailability.FreeUntil(occupancy, "102", Periods[1], Periods));
        Assert.Null(RoomAvailability.FreeUntil(occupancy, "103", Periods[1], Periods)); // aucun cours de la journée
        Assert.Null(RoomAvailability.FreeUntil(occupancy, "102", Periods[5], Periods)); // après le dernier cours
        Assert.Equal(new TimeOnly(17, 0), RoomAvailability.BusyUntil(occupancy, "102", Periods[3], Periods)); // 2 créneaux
    }

    // ---------- État de la journée ----------

    [Fact]
    public void Sunday_never_lists_rooms_as_free()
    {
        var (status, period, _) = RoomAvailability.StateAt(new DateOnly(2026, 11, 22), new TimeOnly(10, 30), From, To, Periods, []);
        Assert.Equal(RoomDayStatus.NoClassDay, status);
        Assert.Null(period);
    }

    [Fact]
    public void Outside_the_validity_dates_there_is_no_false_free()
    {
        Assert.Equal(RoomDayStatus.OutOfPeriod, RoomAvailability.StateAt(new DateOnly(2027, 1, 14), new TimeOnly(10, 30), From, To, Periods, []).Status);
        Assert.Equal(RoomDayStatus.OutOfPeriod, RoomAvailability.StateAt(new DateOnly(2026, 9, 10), new TimeOnly(10, 30), From, To, Periods, []).Status);
    }

    [Fact]
    public void A_day_without_classes_shows_its_label()
    {
        var closures = new[] { new Closure(Guid.NewGuid(), "Semaine d'examens", new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 21)) };
        var (status, _, label) = RoomAvailability.StateAt(Thursday, new TimeOnly(10, 30), From, To, Periods, closures);
        Assert.Equal(RoomDayStatus.Closed, status);
        Assert.Equal("Semaine d'examens", label);
    }

    [Theory]
    [InlineData(7, 0, RoomDayStatus.BeforeHours, 1)]
    [InlineData(9, 0, RoomDayStatus.Open, 1)]
    [InlineData(10, 5, RoomDayStatus.Open, 2)]   // pause : créneau suivant
    [InlineData(18, 44, RoomDayStatus.Open, 6)]
    [InlineData(18, 45, RoomDayStatus.AfterHours, null)]
    [InlineData(23, 0, RoomDayStatus.AfterHours, null)]
    public void The_reference_period_follows_the_faculty_clock(int hour, int minute, RoomDayStatus expected, int? period)
    {
        var (status, current, _) = RoomAvailability.StateAt(Thursday, new TimeOnly(hour, minute), From, To, Periods, []);
        Assert.Equal(expected, status);
        Assert.Equal(period, current?.Number);
    }

    [Fact]
    public void A_busy_report_expires_at_the_end_of_its_period()
    {
        var end = new DateTimeOffset(2026, 11, 19, 10, 45, 0, TimeSpan.Zero); // 11:45 à Monastir
        Assert.True(RoomAvailability.ReportActive(end, end.AddMinutes(-1)));
        Assert.False(RoomAvailability.ReportActive(end, end));
        Assert.False(RoomAvailability.ReportActive(end, end.AddHours(3)));
    }
}
