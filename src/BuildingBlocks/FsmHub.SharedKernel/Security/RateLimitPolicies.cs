namespace FsmHub.SharedKernel.Security;

public static class RateLimitPolicies
{
    /// <summary>Routes sensibles d'authentification (inscription, connexion, codes…), par IP.</summary>
    public const string Auth = "auth";

    /// <summary>Recherche globale : 60 recherches par minute et par compte.</summary>
    public const string Search = "search";
}
