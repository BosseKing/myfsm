using FsmHub.Modules.Groups.Domain;

namespace FsmHub.UnitTests.Groups;

public sealed class GroupReplacementMatcherTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 3, 30, 0, TimeSpan.Zero);

    private static StudentGroup Group(string id, string name)
    {
        GroupNameParser.TryParse(name, out var parsed);
        return StudentGroup.Create(2026, id, name, null, parsed, Now);
    }

    [Fact]
    public void Removed_class_is_matched_to_the_new_class_with_the_same_normalized_name()
    {
        var old = Group("-951", "MPISI1-TD1-TP1");
        var replacement = Group("-99951", "mpisi1 td1 tp1");
        var other = Group("-1", "LEEA1ATD1TP1");

        var match = Assert.Single(GroupReplacementMatcher.Match([old], [replacement, other]));

        Assert.Same(old, match.Removed);
        Assert.Same(replacement, match.Replacement);
    }

    [Fact]
    public void Removed_class_without_same_name_has_no_replacement()
    {
        var old = Group("-1", "LEEA1ATD1TP1");

        var match = Assert.Single(GroupReplacementMatcher.Match([old], [Group("-2", "LEEA1ATD1TP2")]));

        Assert.Null(match.Replacement);
    }

    [Fact]
    public void Several_candidates_with_the_same_name_are_ambiguous()
    {
        var old = Group("-951", "MPISI1-TD1-TP1");

        var match = Assert.Single(GroupReplacementMatcher.Match([old], [Group("-1", "MPISI1-TD1-TP1"), Group("-2", "MPISI1 TD1 TP1")]));

        Assert.Null(match.Replacement);
    }

    [Fact]
    public void Inactive_candidates_are_ignored()
    {
        var old = Group("-951", "MPISI1-TD1-TP1");
        var inactive = Group("-99951", "MPISI1-TD1-TP1");
        inactive.Deactivate(Now);

        Assert.Null(Assert.Single(GroupReplacementMatcher.Match([old], [inactive])).Replacement);
    }
}
