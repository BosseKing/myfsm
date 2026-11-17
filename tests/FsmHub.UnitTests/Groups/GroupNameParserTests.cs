using FsmHub.Modules.Groups.Domain;
using FsmHub.Modules.Timetable.Infrastructure;

namespace FsmHub.UnitTests.Groups;

public sealed class GroupNameParserTests
{
    [Theory]
    // Licences
    [InlineData("LEEA1TD2TP3", "LEEA", 1, null, 2, 3)]
    [InlineData("LPE3 TD1TP2", "LPE", 3, null, 1, 2)]          // espace (réel)
    [InlineData("LEEA1BTD5TP09", "LEEA", 1, "B", 5, 9)]        // zéro initial (réel)
    [InlineData("leea1td2tp3", "LEEA", 1, null, 2, 3)]
    // Sections A / B / C
    [InlineData("LEEA1ATD1TP1", "LEEA", 1, "A", 1, 1)]
    [InlineData("LGLSI3-A-TD1TP1", "LGLSI", 3, "A", 1, 1)]
    [InlineData("LBDAD1-ATD1TP3", "LBDAD", 1, "A", 1, 3)]
    [InlineData("LSI1BTD8TP16", "LSI", 1, "B", 8, 16)]
    // Masters
    [InlineData("MPISI1-TD1-TP1", "MPISI", 1, null, 1, 1)]
    [InlineData("MPAPCE1-TD1TP2", "MPAPCE", 1, null, 1, 2)]
    [InlineData("MPITC2", "MPITC", 2, null, null, null)]
    [InlineData("MRSRAIA1", "MRSRAIA", 1, null, null, null)]
    // Cycle préparatoire : groupe Gn rangé dans Td
    [InlineData("MP1-G1", "MP", 1, null, 1, null)]
    [InlineData("PC2-G2", "PC", 2, null, 2, null)]
    // Parcours : rangé dans Section, en minuscules
    [InlineData("MPSD1-pinfo", "MPSD", 1, "info", null, null)]
    [InlineData("MPSD1-pmaths", "MPSD", 1, "maths", null, null)]
    // Autres cas
    [InlineData("LEEA1TD2", "LEEA", 1, null, 2, null)]
    [InlineData("LEEA1", "LEEA", 1, null, null, null)]
    [InlineData("LEEA1TP3", "LEEA", 1, null, null, 3)]
    public void Parses_real_edupage_formats(string name, string program, int level, string? section, int? td, int? tp)
    {
        Assert.True(GroupNameParser.TryParse(name, out var parsed));
        Assert.Equal(new ParsedGroupName(program, level, section, td, tp), parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("RECHERCHE")]        // réel
    [InlineData("LC1BRD6TP12")]      // réel (S2 2025-2026) : coquille « RD »
    [InlineData("LEEA")]
    [InlineData("1TD2TP3")]
    [InlineData("LEEA0TD1")]
    [InlineData("LEEA12TD1")]
    [InlineData("LEEA1TP3TD2")]
    [InlineData("LEEA1TD")]
    [InlineData("Master Recherche")]
    public void Rejects_names_outside_the_format(string? name)
    {
        Assert.False(GroupNameParser.TryParse(name, out var parsed));
        Assert.Null(parsed);
    }

    [Fact]
    public void All_real_class_names_parse_except_RECHERCHE()
    {
        using var json = Fixtures.Load(Fixtures.Timetable20);
        var classes = EduPageClient.ParseTimetableData("20", json.RootElement).Classes;

        var unparsed = classes.Where(c => !GroupNameParser.TryParse(c.Short, out _)).Select(c => c.Short.Trim()).Order().ToList();

        Assert.Equal(199, classes.Count);
        Assert.Equal(["RECHERCHE"], unparsed);
    }

    [Fact]
    public void Unparsed_name_is_still_stored_with_null_components()
    {
        var group = StudentGroup.Create(2026, "*313", "RECHERCHE", "RECHERCHE", parsed: null, DateTimeOffset.UtcNow);

        Assert.Equal("RECHERCHE", group.FullName);
        Assert.Null(group.Program);
        Assert.Null(group.Level);
        Assert.Null(group.Section);
        Assert.Null(group.Td);
        Assert.Null(group.Tp);
        Assert.False(group.IsParsed);
    }
}
