using FsmHub.Modules.Identity.Domain;

namespace FsmHub.UnitTests.Identity;

public sealed class UserTokenTests
{
    private const string GoodHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string BadHash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private static readonly DateTimeOffset Now = new(2026, 11, 16, 10, 0, 0, TimeSpan.Zero);

    private static UserToken NewCode(TimeSpan? lifetime = null, int maxAttempts = 5) =>
        UserToken.Issue(Guid.NewGuid(), TokenPurpose.UniversityEmailVerification, "x@fsm.u-monastir.tn",
            GoodHash, Now, lifetime ?? TimeSpan.FromMinutes(15), maxAttempts);

    [Fact]
    public void Correct_code_succeeds_and_is_consumed()
    {
        var token = NewCode();

        Assert.Equal(TokenCheckResult.Success, token.Check(GoodHash, Now.AddMinutes(1)));
        Assert.NotNull(token.ConsumedAt);
        Assert.Equal(TokenCheckResult.AlreadyUsed, token.Check(GoodHash, Now.AddMinutes(2)));
    }

    [Fact]
    public void Code_expires_after_15_minutes()
    {
        var token = NewCode();

        Assert.Equal(TokenCheckResult.Expired, token.Check(GoodHash, Now.AddMinutes(15)));
        Assert.Null(token.ConsumedAt);
    }

    [Fact]
    public void Code_is_still_valid_just_before_expiry()
    {
        var token = NewCode();

        Assert.Equal(TokenCheckResult.Success, token.Check(GoodHash, Now.AddMinutes(15).AddSeconds(-1)));
    }

    [Fact]
    public void Each_wrong_attempt_decrements_remaining_attempts()
    {
        var token = NewCode();

        Assert.Equal(TokenCheckResult.Invalid, token.Check(BadHash, Now));
        Assert.Equal(4, token.RemainingAttempts);
        Assert.Equal(TokenCheckResult.Invalid, token.Check(BadHash, Now));
        Assert.Equal(3, token.RemainingAttempts);
    }

    [Fact]
    public void Fifth_wrong_attempt_locks_the_code_even_for_the_right_value()
    {
        var token = NewCode();
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(TokenCheckResult.Invalid, token.Check(BadHash, Now));
        }

        Assert.Equal(TokenCheckResult.TooManyAttempts, token.Check(BadHash, Now));
        Assert.Equal(TokenCheckResult.TooManyAttempts, token.Check(GoodHash, Now));
        Assert.False(token.IsUsable(Now));
    }

    [Fact]
    public void Right_code_on_the_fifth_attempt_still_succeeds()
    {
        var token = NewCode();
        for (var i = 0; i < 4; i++)
        {
            token.Check(BadHash, Now);
        }

        Assert.Equal(TokenCheckResult.Success, token.Check(GoodHash, Now));
    }

    [Fact]
    public void Invalidated_code_can_no_longer_be_used()
    {
        var token = NewCode();
        token.Invalidate(Now);

        Assert.Equal(TokenCheckResult.AlreadyUsed, token.Check(GoodHash, Now));
    }

    [Fact]
    public void Password_reset_code_lasts_one_hour()
    {
        var token = NewCode(TimeSpan.FromHours(1));

        Assert.Equal(TokenCheckResult.Success, token.Check(GoodHash, Now.AddMinutes(59)));
        Assert.Equal(TokenCheckResult.Expired, NewCode(TimeSpan.FromHours(1)).Check(GoodHash, Now.AddMinutes(60)));
    }
}
