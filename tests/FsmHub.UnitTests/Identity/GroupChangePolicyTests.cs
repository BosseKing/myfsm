using FsmHub.Modules.Identity.Domain;

namespace FsmHub.UnitTests.Identity;

public sealed class GroupChangePolicyTests
{
    private static readonly DateTimeOffset Registered = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Free_during_the_first_24_hours_even_after_several_changes()
    {
        var lastChange = Registered.AddHours(2);
        var decision = GroupChangePolicy.Evaluate(Registered, lastChange, mustReselectGroup: false, Registered.AddHours(23));

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Changes_made_during_the_free_period_do_not_start_the_cooldown()
    {
        var lastChange = Registered.AddHours(23);
        var decision = GroupChangePolicy.Evaluate(Registered, lastChange, false, Registered.AddHours(25));

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void First_change_after_the_free_period_is_allowed()
    {
        var decision = GroupChangePolicy.Evaluate(Registered, lastChangedAt: null, false, Registered.AddDays(10));

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void Second_change_within_30_days_is_denied_with_next_allowed_date()
    {
        var lastChange = Registered.AddDays(5);
        var decision = GroupChangePolicy.Evaluate(Registered, lastChange, false, Registered.AddDays(20));

        Assert.False(decision.IsAllowed);
        Assert.Equal(lastChange.AddDays(30), decision.NextAllowedAt);
    }

    [Fact]
    public void Allowed_again_exactly_30_days_after_the_last_change()
    {
        var lastChange = Registered.AddDays(5);
        var decision = GroupChangePolicy.Evaluate(Registered, lastChange, false, lastChange.AddDays(30));

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void New_academic_year_ignores_the_cooldown()
    {
        var lastChange = Registered.AddDays(5);
        var decision = GroupChangePolicy.Evaluate(Registered, lastChange, mustReselectGroup: true, Registered.AddDays(6));

        Assert.True(decision.IsAllowed);
    }

    [Fact]
    public void User_change_group_applies_the_policy_and_clears_the_reselection_flag()
    {
        var groupA = Guid.NewGuid();
        var groupB = Guid.NewGuid();
        var groupC = Guid.NewGuid();
        var user = User.RegisterStudent("Amira", "Ben Salah", "amira@example.com", "hash", groupA, Registered);

        Assert.True(user.ChangeGroup(groupB, Registered.AddDays(2)).IsSuccess);
        var denied = user.ChangeGroup(groupC, Registered.AddDays(3));
        Assert.False(denied.IsSuccess);
        Assert.Equal("group_change_too_soon", denied.Error!.Code);
        Assert.Equal(groupB, user.GroupId);

        user.RequireGroupReselectionForTests();
        Assert.True(user.ChangeGroup(groupC, Registered.AddDays(4)).IsSuccess);
        Assert.False(user.MustReselectGroup);
        Assert.Equal(groupC, user.GroupId);
    }

    [Fact]
    public void Confirming_the_same_group_does_not_consume_the_monthly_change()
    {
        var group = Guid.NewGuid();
        var user = User.RegisterStudent("Amira", "Ben Salah", "amira@example.com", "hash", group, Registered);
        user.RequireGroupReselectionForTests();

        Assert.True(user.ChangeGroup(group, Registered.AddDays(10)).IsSuccess);
        Assert.False(user.MustReselectGroup);
        Assert.Null(user.GroupChangedAt);
    }
}

internal static class UserTestExtensions
{
    /// <summary>Équivaut à l'effet de « nouvelle année universitaire » (fait en SQL en production).</summary>
    public static void RequireGroupReselectionForTests(this User user) =>
        typeof(User).GetProperty(nameof(User.MustReselectGroup))!.SetValue(user, true);
}
