using FsmHub.Modules.Timetable.Application;
using FsmHub.Modules.Timetable.Domain;
using FsmHub.Modules.Timetable.Infrastructure;

namespace FsmHub.UnitTests.Timetable;

/// <summary>Alternance A / B, cours communs, garde-fou : sur la réponse EduPage réelle (n° 20, Semestre I 2026-2027).</summary>
public sealed class ClassTimetableTests
{
    private static BuiltTimetable Build()
    {
        using var json = Fixtures.Load(Fixtures.Timetable20);
        return ClassTimetableBuilder.Build(EduPageClient.ParseTimetableData("20", json.RootElement));
    }

    // ---------- Semaines A / B ----------

    [Fact]
    public void Validity_starting_on_a_sunday_makes_the_following_monday_the_first_week_A()
    {
        var anchor = WeekParity.FirstTeachingMonday(new DateOnly(2026, 9, 13)); // dimanche

        Assert.Equal(new DateOnly(2026, 9, 14), anchor);
        Assert.Equal(WeekLetter.A, WeekParity.Of(new DateOnly(2026, 9, 14), anchor, inverted: false));
        Assert.Equal(WeekLetter.A, WeekParity.Of(new DateOnly(2026, 9, 19), anchor, inverted: false)); // samedi, même semaine
        Assert.Equal(WeekLetter.B, WeekParity.Of(new DateOnly(2026, 9, 21), anchor, inverted: false));
        Assert.Equal(WeekLetter.A, WeekParity.Of(new DateOnly(2026, 9, 28), anchor, inverted: false));
    }

    [Theory]
    [InlineData("2026-11-16", WeekLetter.B)] // 9 semaines après le 14/09 : impair
    [InlineData("2026-11-23", WeekLetter.A)]
    [InlineData("2026-12-31", WeekLetter.B)] // semaine du 28/12 : 15 semaines après
    [InlineData("2026-09-07", WeekLetter.B)] // avant l'ancre : l'alternance continue
    [InlineData("2026-08-31", WeekLetter.A)]
    public void Parity_alternates_every_monday(string date, WeekLetter expected)
    {
        var anchor = new DateOnly(2026, 9, 14);
        var day = DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, WeekParity.Of(day, anchor, inverted: false));
        Assert.NotEqual(expected, WeekParity.Of(day, anchor, inverted: true)); // l'admin inverse l'alternance
    }

    [Fact]
    public void A_sunday_belongs_to_the_week_of_the_monday_before_it()
    {
        var anchor = new DateOnly(2026, 9, 14);
        Assert.Equal(WeekParity.MondayOf(new DateOnly(2026, 11, 22)), new DateOnly(2026, 11, 16));
        Assert.Equal(WeekParity.Of(new DateOnly(2026, 11, 16), anchor, false), WeekParity.Of(new DateOnly(2026, 11, 22), anchor, false));
    }

    [Theory]
    [InlineData("10", WeekPattern.A)]
    [InlineData("01", WeekPattern.B)]
    [InlineData("11", WeekPattern.All)]
    [InlineData("", WeekPattern.All)]
    public void Edupage_week_masks_are_read(string mask, WeekPattern expected) =>
        Assert.Equal(expected, WeekPatterns.Parse(mask));

    [Fact]
    public void A_week_only_session_is_shown_in_its_week_only()
    {
        Assert.True(WeekPattern.A.Includes(WeekLetter.A));
        Assert.False(WeekPattern.A.Includes(WeekLetter.B));
        Assert.True(WeekPattern.All.Includes(WeekLetter.B));
    }

    // ---------- Construction depuis EduPage ----------

    [Fact]
    public void Real_timetable_is_built_with_periods_validity_and_alternating_weeks()
    {
        var timetable = Build();

        Assert.Equal(2121, timetable.Sessions.Count); // une séance par créneau placé
        Assert.Equal(6, timetable.Periods.Count);
        Assert.Equal(new TimeOnly(8, 30), timetable.Periods[0].Start);
        Assert.Equal(new DateOnly(2026, 9, 13), timetable.ValidFrom); // « Validité: 13/09/2026-31/12/2026 »
        Assert.Equal(new DateOnly(2026, 12, 31), timetable.ValidTo);
        Assert.Equal(375, timetable.Sessions.Count(s => s.Weeks == WeekPattern.A));
        Assert.Equal(372, timetable.Sessions.Count(s => s.Weeks == WeekPattern.B));
        Assert.All(timetable.Sessions, s => Assert.InRange(s.Day, 1, 6));
    }

    [Fact]
    public void A_lesson_shared_by_several_classes_is_one_session_listing_all_of_them()
    {
        var timetable = Build();

        var shared = timetable.Sessions.Where(s => s.Subject.StartsWith("Algèbre génerale", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(shared);
        var session = shared.First(s => s.Classes.Count == 4);
        Assert.Equal("CR", session.Kind); // suffixe « cr » retiré du nom et converti en type
        Assert.DoesNotContain("cr", session.Subject.Split(' '), StringComparer.OrdinalIgnoreCase);
        Assert.All(session.Classes, c => Assert.Null(c.Subgroup)); // classe complète pour chacune

        // Environ 40 % des cours EduPage sont communs à plusieurs classes.
        Assert.True(timetable.Sessions.Count(s => s.Classes.Count > 1) > 500);
    }

    [Fact]
    public void Two_hour_sessions_span_two_periods()
    {
        var timetable = Build();

        var twoHours = timetable.Sessions.First(s => s.EndPeriod == s.StartPeriod + 1);
        Assert.Equal(timetable.Periods.Single(p => p.Number == twoHours.EndPeriod).End, twoHours.End);
    }

    [Fact]
    public void Subgroup_is_labelled_per_class_in_a_shared_lesson()
    {
        // Cours commun : « Groupe 1 » de la classe C1 et toute la classe C2 (aucun cas dans les données réelles actuelles).
        var data = new EduPageTimetableData("1", 2026, new Dictionary<string, System.Text.Json.JsonElement>
        {
            ["periods"] = Json("""[{"period":"1","starttime":"08:30","endtime":"10:00"},{"period":"2","starttime":"10:15","endtime":"11:45"}]"""),
            ["subjects"] = Json("""[{"id":"s1","name":"Physique TP"}]"""),
            ["teachers"] = Json("""[{"id":"t1","short":"  BEN   SALAH.M "}]"""),
            ["classrooms"] = Json("""[{"id":"r1","name":"Labo 2","short":"L2"}]"""),
            ["groups"] = Json("""[{"id":"g1","name":"Groupe 1","classid":"C1","entireclass":false},{"id":"g2","name":"Classe complète","classid":"C2","entireclass":true}]"""),
            ["lessons"] = Json("""[{"id":"l1","subjectid":"s1","teacherids":["t1"],"classids":["C1","C2"],"groupids":["g1","g2"],"durationperiods":2}]"""),
            ["cards"] = Json("""[{"id":"c1","lessonid":"l1","period":"1","days":"010000","weeks":"10","classroomids":["r1"]}]"""),
        });

        var session = Assert.Single(ClassTimetableBuilder.Build(data).Sessions);

        Assert.Equal(("Physique", "TP"), (session.Subject, session.Kind));
        Assert.Equal((2, 1, 2), (session.Day, session.StartPeriod, session.EndPeriod)); // mardi, 2 créneaux
        Assert.Equal((new TimeOnly(8, 30), new TimeOnly(11, 45)), (session.Start, session.End));
        Assert.Equal(WeekPattern.A, session.Weeks);
        Assert.Equal(["BEN SALAH.M"], session.Teachers);
        Assert.Equal(["L2"], session.Rooms);
        Assert.Equal([new SessionClass("C1", "Groupe 1"), new SessionClass("C2", null)], session.Classes);
    }

    private static System.Text.Json.JsonElement Json(string json) => System.Text.Json.JsonDocument.Parse(json).RootElement.Clone();

    [Fact]
    public void Teachers_are_kept_only_as_display_names()
    {
        var timetable = Build();

        var withTeacher = timetable.Sessions.First(s => s.Teachers.Count > 0);
        Assert.StartsWith("Enseignant ", withTeacher.Teachers[0]); // fixture pseudonymisée
    }

    [Theory]
    [InlineData("Algèbre1 CR", "Algèbre1", "CR")]
    [InlineData("Systèmes D'Exploitation 1 TP", "Systèmes D'Exploitation 1", "TP")]
    [InlineData("Algèbre génerale et calcul algebrique  cr", "Algèbre génerale et calcul algebrique", "CR")]
    [InlineData("Anglais", "Anglais", null)]
    [InlineData("TD", "TD", null)]
    public void Session_kind_is_taken_from_the_subject_suffix(string raw, string subject, string? kind) =>
        Assert.Equal((subject, kind), SessionNaming.Split(raw));

    [Theory]
    [InlineData("Validité: 13/09/2026-31/12/2026", "2026-09-13", "2026-12-31")]
    [InlineData("Validité : 1/2/2027 – 30/5/2027", "2027-02-01", "2027-05-30")]
    public void Validity_text_is_parsed(string text, string from, string to)
    {
        var validity = TimetableValidity.Parse(text);

        Assert.Equal(DateOnly.Parse(from, System.Globalization.CultureInfo.InvariantCulture), validity!.Value.From);
        Assert.Equal(DateOnly.Parse(to, System.Globalization.CultureInfo.InvariantCulture), validity.Value.To);
    }

    // ---------- Garde-fou ----------

    [Theory]
    [InlineData(2121, null, true)]   // premier import
    [InlineData(2000, 2121, true)]   // petite baisse
    [InlineData(1061, 2121, true)]   // exactement la moitié : accepté
    [InlineData(300, 2121, false)]   // import tronqué
    [InlineData(0, null, false)]     // vide
    [InlineData(0, 2121, false)]
    public void Guard_blocks_empty_or_heavily_truncated_imports(int sessions, int? current, bool accepted)
    {
        var decision = TimetableImportGuard.Evaluate(sessions, current);

        Assert.Equal(accepted, decision.Accepted);
        Assert.Equal(accepted, decision.Reason is null);
    }
}
