using FsmHub.Modules.Identity.Domain;

namespace FsmHub.UnitTests.Identity;

public sealed class SessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Sliding = TimeSpan.FromDays(30);
    private static readonly TimeSpan Absolute = TimeSpan.FromDays(90);

    [Fact]
    public void Refresh_extends_the_sliding_expiry()
    {
        var session = Session.Start(Guid.NewGuid(), null, null, Now, Sliding, Absolute);
        var token = session.IssueToken("h1", Now);

        session.Rotate(token, "h2", Now.AddDays(20), Sliding, null);

        Assert.Equal(Now.AddDays(50), session.ExpiresAt);
        Assert.NotNull(token.UsedAt);
    }

    [Fact]
    public void Sliding_expiry_never_exceeds_the_90_day_absolute_lifetime()
    {
        var session = Session.Start(Guid.NewGuid(), null, null, Now, Sliding, Absolute);

        session.Touch(Now.AddDays(80), Sliding);

        Assert.Equal(Now.AddDays(90), session.ExpiresAt);
        Assert.True(session.IsActive(Now.AddDays(89)));
        Assert.False(session.IsActive(Now.AddDays(90)));
    }

    [Fact]
    public void Inactive_session_expires_after_30_days()
    {
        var session = Session.Start(Guid.NewGuid(), null, null, Now, Sliding, Absolute);

        Assert.True(session.IsActive(Now.AddDays(29)));
        Assert.False(session.IsActive(Now.AddDays(30)));
    }

    [Fact]
    public void Revoked_session_is_inactive()
    {
        var session = Session.Start(Guid.NewGuid(), null, null, Now, Sliding, Absolute);

        Assert.True(session.Revoke("logout", Now));
        Assert.False(session.Revoke("logout", Now));
        Assert.False(session.IsActive(Now));
    }
}

public sealed class EmailRulesTests
{
    [Theory]
    [InlineData("nom.prenom@fsm.u-monastir.tn", true)]
    [InlineData("NOM.Prenom@FSM.U-Monastir.TN", true)]
    [InlineData("  nom@fsm.u-monastir.tn  ", true)]
    [InlineData("nom@gmail.com", false)]
    [InlineData("nom@etud.fsm.u-monastir.tn", false)]     // sous-domaine refusé
    [InlineData("nom@fsm.u-monastir.tn.evil.com", false)]
    [InlineData("nom@u-monastir.tn", false)]
    [InlineData("@fsm.u-monastir.tn", false)]
    [InlineData("a@b@fsm.u-monastir.tn", false)]
    public void Only_fsm_university_addresses_are_accepted(string email, bool expected) =>
        Assert.Equal(expected, EmailRules.IsUniversityEmail(email));
}
