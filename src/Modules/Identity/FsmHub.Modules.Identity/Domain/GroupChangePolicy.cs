namespace FsmHub.Modules.Identity.Domain;

public readonly record struct GroupChangeDecision(bool IsAllowed, DateTimeOffset? NextAllowedAt)
{
    public static GroupChangeDecision Allowed => new(true, null);
    public static GroupChangeDecision DeniedUntil(DateTimeOffset next) => new(false, next);
}

/// <summary>
/// Règles de changement de classe :
/// <list type="bullet">
/// <item>libre pendant 24 h après l'inscription ;</item>
/// <item>ensuite, un changement maximum par période de 30 jours glissants depuis le dernier changement ;</item>
/// <item>sans restriction quand l'admin a imposé un nouveau choix (nouvelle année universitaire).</item>
/// </list>
/// Les changements faits pendant les 24 h libres ne déclenchent pas le délai de 30 jours.
/// </summary>
public static class GroupChangePolicy
{
    public static readonly TimeSpan FreePeriod = TimeSpan.FromHours(24);
    public static readonly TimeSpan Cooldown = TimeSpan.FromDays(30);

    public static GroupChangeDecision Evaluate(
        DateTimeOffset registeredAt,
        DateTimeOffset? lastChangedAt,
        bool mustReselectGroup,
        DateTimeOffset now)
    {
        if (mustReselectGroup)
        {
            return GroupChangeDecision.Allowed;
        }

        var freeUntil = registeredAt + FreePeriod;
        if (now < freeUntil)
        {
            return GroupChangeDecision.Allowed;
        }

        if (lastChangedAt is null || lastChangedAt.Value < freeUntil)
        {
            return GroupChangeDecision.Allowed;
        }

        var next = lastChangedAt.Value + Cooldown;
        return now >= next ? GroupChangeDecision.Allowed : GroupChangeDecision.DeniedUntil(next);
    }
}
