namespace FsmHub.SharedKernel.Security;

/// <summary>Noms des claims présents dans l'access token JWT.</summary>
public static class AppClaims
{
    public const string UserId = "sub";
    public const string SessionId = "sid";
    public const string Role = "role";
    public const string Email = "email";
    public const string Name = "name";
    public const string Verified = "verified";
    public const string GroupId = "group_id";
    public const string MustReselectGroup = "must_reselect_group";
    public const string MustChangePassword = "must_change_password";

    /// <summary>Claim posé par l'authentification par clé d'API (nom de la clé).</summary>
    public const string ApiKey = "api_key";
}
