using System.ComponentModel.DataAnnotations;

namespace FsmHub.Modules.Identity.Application;

public sealed class AuthOptions
{
    public const string Section = "Auth";

    [Range(1, 60)] public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Durée glissante d'une session (prolongée à chaque refresh).</summary>
    [Range(1, 365)] public int RefreshTokenDays { get; set; } = 30;

    /// <summary>Durée de vie absolue d'une session : reconnexion obligatoire au-delà.</summary>
    [Range(1, 365)] public int SessionMaxDays { get; set; } = 90;

    public RefreshCookieOptions RefreshCookie { get; set; } = new();

    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(AccessTokenMinutes);
    public TimeSpan SessionSlidingLifetime => TimeSpan.FromDays(RefreshTokenDays);
    public TimeSpan SessionAbsoluteLifetime => TimeSpan.FromDays(SessionMaxDays);
}

public sealed class RefreshCookieOptions
{
    public string Name { get; set; } = "fsmhub_refresh";

    /// <summary>Domaine parent partagé avec le frontend (ex : .fsmhub.tn). Vide = domaine de l'API uniquement.</summary>
    public string? Domain { get; set; }

    /// <summary>Le cookie n'est envoyé qu'aux routes d'authentification.</summary>
    public string Path { get; set; } = "/api/auth";

    public bool Secure { get; set; } = true;
}

public sealed class SecurityOptions
{
    public const string Section = "Security";

    /// <summary>Clé HMAC des codes à 6 chiffres (au moins 32 caractères aléatoires).</summary>
    [Required, MinLength(32)] public string CodeHashKey { get; set; } = string.Empty;
}

public sealed class LoginThrottleOptions
{
    public const string Section = "LoginThrottle";

    [Range(1, 1000)] public int MaxFailuresPerEmail { get; set; } = 5;

    /// <summary>Plus élevé que par e-mail : tout le Wi-Fi de la fac sort par la même IP (NAT).</summary>
    [Range(1, 10000)] public int MaxFailuresPerIp { get; set; } = 30;

    [Range(1, 1440)] public int WindowMinutes { get; set; } = 15;
}

public sealed class FrontendOptions
{
    public const string Section = "Frontend";

    /// <summary>URL du frontend, utilisée dans les liens envoyés par e-mail (ex : https://fsmhub.tn).</summary>
    [Required, Url] public string BaseUrl { get; set; } = string.Empty;
}

public sealed class BootstrapAdminOptions
{
    public const string Section = "Bootstrap";

    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }
    public string AdminFirstName { get; set; } = "Admin";
    public string AdminLastName { get; set; } = "FSM Hub";
}
