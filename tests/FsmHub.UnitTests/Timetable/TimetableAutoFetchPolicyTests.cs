using FsmHub.Modules.Timetable.Domain;

namespace FsmHub.UnitTests.Timetable;

/// <summary>Récupération automatique quand aucun emploi du temps n'existe : visites espacées de 5 min, arrêt après 24 h d'échecs.</summary>
public sealed class TimetableAutoFetchPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 17, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Visits_trigger_at_most_one_attempt_every_five_minutes()
    {
        var policy = new TimetableAutoFetchPolicy();
        Assert.True(policy.CanAttemptOnVisit(T0)); // aucun essai encore

        policy.RecordAttempt(T0);

        Assert.False(policy.CanAttemptOnVisit(T0.AddSeconds(20)));
        Assert.False(policy.CanAttemptOnVisit(T0.AddMinutes(4).AddSeconds(59)));
        Assert.True(policy.CanAttemptOnVisit(T0.AddMinutes(5)));
    }

    [Fact]
    public void Automatic_retries_back_off_up_to_fifteen_minutes()
    {
        var policy = new TimetableAutoFetchPolicy();
        var now = T0;
        var delays = new List<TimeSpan>();

        for (var i = 0; i < 8; i++)
        {
            policy.RecordAttempt(now);
            policy.RecordFailure(now, "EduPage injoignable");
            delays.Add(policy.NextAttemptAt!.Value - now);
            now = policy.NextAttemptAt.Value;
        }

        Assert.Equal(
            new[] { 0.5, 1, 2, 4, 8, 15, 15, 15 }.Select(TimeSpan.FromMinutes),
            delays);
        Assert.Equal(AutoFetchState.Retrying, policy.State);
        Assert.Equal(8, policy.ConsecutiveFailures);
        Assert.Equal(T0, policy.FailingSince);
    }

    [Fact]
    public void After_24_hours_of_consecutive_failures_retries_stop_until_a_timetable_exists()
    {
        var policy = new TimetableAutoFetchPolicy();
        var now = T0;

        // Échecs toutes les 15 min pendant un peu moins de 24 h : on continue d'essayer.
        while (now < T0.AddHours(24).AddMinutes(-15))
        {
            policy.RecordAttempt(now);
            Assert.False(policy.RecordFailure(now, "EduPage injoignable"));
            now = now.AddMinutes(15);
        }

        Assert.Equal(AutoFetchState.Retrying, policy.State);

        // L'échec qui atteint 24 h depuis le premier : arrêt.
        now = T0.AddHours(24);
        policy.RecordAttempt(now);
        Assert.True(policy.RecordFailure(now, "EduPage injoignable"));

        Assert.Equal(AutoFetchState.Stopped, policy.State);
        Assert.Equal(now, policy.StoppedAt);
        Assert.Null(policy.NextAttemptAt);
        Assert.Equal("EduPage injoignable", policy.LastError);
        Assert.False(policy.CanAttemptOnVisit(now.AddHours(3))); // les visites ne relancent plus rien

        // La synchro nocturne (ou l'admin) importe un emploi du temps : tout repart à zéro.
        policy.Reset();

        Assert.Equal(AutoFetchState.Idle, policy.State);
        Assert.Equal(0, policy.ConsecutiveFailures);
        Assert.Null(policy.FailingSince);
        Assert.Null(policy.StoppedAt);
        Assert.True(policy.CanAttemptOnVisit(now.AddMinutes(5)));
    }

    [Fact]
    public void A_success_resets_the_failure_streak_and_the_back_off()
    {
        var policy = new TimetableAutoFetchPolicy();
        policy.RecordAttempt(T0);
        policy.RecordFailure(T0, "x");
        policy.RecordAttempt(T0.AddMinutes(1));
        policy.RecordFailure(T0.AddMinutes(1), "x");

        policy.Reset();
        policy.RecordAttempt(T0.AddHours(1));
        policy.RecordFailure(T0.AddHours(1), "y");

        Assert.Equal(1, policy.ConsecutiveFailures);
        Assert.Equal(T0.AddHours(1), policy.FailingSince);
        Assert.Equal(TimeSpan.FromSeconds(30), policy.NextAttemptAt - T0.AddHours(1));
    }
}
