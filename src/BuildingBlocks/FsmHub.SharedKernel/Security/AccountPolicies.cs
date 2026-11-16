using System.Security.Claims;

namespace FsmHub.SharedKernel.Security;

public static class AccountPolicies
{
    /// <summary>Faux si l'utilisateur doit rechoisir sa classe ou changer son mot de passe.</summary>
    public static bool IsComplete(ClaimsPrincipal user) =>
        !user.HasClaim(AppClaims.MustReselectGroup, "true") && !user.HasClaim(AppClaims.MustChangePassword, "true");
}
