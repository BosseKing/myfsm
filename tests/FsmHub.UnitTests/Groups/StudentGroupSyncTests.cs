using FsmHub.Modules.Groups.Application;
using FsmHub.Modules.Groups.Domain;

namespace FsmHub.UnitTests.Groups;

public sealed class StudentGroupSyncTests
{
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);

    private static StudentGroup Create(string edupageId, string name)
    {
        GroupNameParser.TryParse(name, out var parsed);
        return StudentGroup.Create(2026, edupageId, name, null, parsed, T0);
    }

    [Fact]
    public void Deactivated_group_is_reactivated_when_it_comes_back()
    {
        var group = Create("1", "LEEA1TD1TP1");
        Assert.True(group.Deactivate(T0.AddDays(1)));
        Assert.False(group.IsActive);

        GroupNameParser.TryParse("LEEA1TD1TP1", out var parsed);
        var change = group.SyncFrom("LEEA1TD1TP1", null, parsed, T0.AddDays(2));

        Assert.Equal(SyncChange.Reactivated, change);
        Assert.True(group.IsActive);
        Assert.Null(group.DeactivatedAt);
    }

    [Fact]
    public void Renamed_group_keeps_its_id_and_is_reparsed()
    {
        var group = Create("1", "LEEA1TD1TP1");
        var id = group.Id;

        GroupNameParser.TryParse("LEEA1TD1TP2", out var parsed);
        var change = group.SyncFrom("LEEA1TD1TP2", null, parsed, T0.AddDays(1));

        Assert.Equal(SyncChange.Updated, change);
        Assert.Equal(id, group.Id);
        Assert.Equal(2, group.Tp);
    }

    [Fact]
    public void Tree_is_organised_program_level_td_tp_and_puts_unparsed_apart()
    {
        var tree = GroupTreeService.Build(
        [
            Create("1", "LEEA1TD2TP4"),
            Create("2", "LEEA1TD2TP3"),
            Create("3", "LEEA1TD1TP1"),
            Create("4", "LEEA2TD1TP1"),
            Create("5", "MPI1TD1TP1"),
            Create("6", "Master Recherche"),
        ]);

        Assert.Equal(["LEEA", "MPI"], tree.Programs.Select(p => p.Program));
        var leea = tree.Programs[0];
        Assert.Equal("Licence Électronique, Électrotechnique et Automatique", leea.Name);
        Assert.Equal(ProgramCategory.Licence, leea.Category);
        // Filière inconnue du catalogue : nom = code, catégorie déduite du préfixe.
        Assert.Equal("MPI", tree.Programs[1].Name);
        Assert.Equal(ProgramCategory.MastereProfessionnel, tree.Programs[1].Category);
        Assert.Equal([1, 2], leea.Levels.Select(l => l.Level));
        Assert.Equal([1, 2], leea.Levels[0].Tds.Select(t => t.Td));
        Assert.Equal([3, 4], leea.Levels[0].Tds[1].Tps.Select(t => t.Tp));
        Assert.Equal("Master Recherche", Assert.Single(tree.Unclassified).FullName);
    }

    [Fact]
    public void Tree_excludes_configured_names_and_splits_tracks_without_td()
    {
        var options = new GroupsOptions { ExcludedNames = ["recherche"] };
        var tree = GroupTreeService.Build(
            [Create("1", "MPSD1-pinfo"), Create("2", "MPSD1-pmaths"), Create("3", "RECHERCHE"), Create("4", "LEEA1TD1TP1")],
            options.IsExcluded);

        Assert.Empty(tree.Unclassified);
        var mpsd1 = tree.Programs.Single(p => p.Program == "MPSD").Levels.Single();
        Assert.Equal(["info", "maths"], mpsd1.Tds.Select(t => t.Section));
        Assert.All(mpsd1.Tds, t => Assert.Null(t.Td));
    }
}
