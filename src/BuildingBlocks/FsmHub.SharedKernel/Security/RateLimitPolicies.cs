namespace FsmHub.SharedKernel.Security;

public static class RateLimitPolicies
{
    /// <summary>Routes sensibles d'authentification (inscription, connexion, codes…), par IP.</summary>
    public const string Auth = "auth";
}
