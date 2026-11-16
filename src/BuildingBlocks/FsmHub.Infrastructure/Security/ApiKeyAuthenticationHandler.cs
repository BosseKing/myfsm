using System.Security.Claims;
using System.Text.Encodings.Web;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FsmHub.Infrastructure.Security;

public sealed class ApiKeyOptions
{
    public const string Section = "ApiKeys";

    /// <summary>
    /// Nom de la clé → empreinte SHA-256 (hex) de la clé. La clé en clair n'est jamais stockée.
    /// Ex : ApiKeys__Keys__GroupSync=&lt;sha256 hex&gt;
    /// </summary>
    public Dictionary<string, string> Keys { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Authentifie un service via l'en-tête X-Api-Key (ex : le scraper EduPage).</summary>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IOptionsMonitor<ApiKeyOptions> apiKeys)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var presented = Request.Headers[HeaderName].ToString();
        if (string.IsNullOrWhiteSpace(presented))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var presentedHash = SecretHashing.Sha256Hex(presented);
        foreach (var (name, expectedHash) in apiKeys.CurrentValue.Keys)
        {
            if (!string.IsNullOrWhiteSpace(expectedHash)
                && expectedHash.Length == presentedHash.Length
                && SecretHashing.FixedTimeEqualsHex(presentedHash, expectedHash))
            {
                var identity = new ClaimsIdentity([new Claim(AppClaims.ApiKey, name)], SchemeName);
                var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
                return Task.FromResult(AuthenticateResult.Success(ticket));
            }
        }

        return Task.FromResult(AuthenticateResult.Fail("Clé d'API invalide."));
    }
}
