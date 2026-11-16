using FsmHub.Modules.Identity.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Identity.Api;

/// <summary>Construit la réponse d'authentification et pose / efface le cookie du refresh token.</summary>
internal sealed class AuthResponseFactory(AuthService auth, IOptions<AuthOptions> options, TimeProvider clock)
{
    private RefreshCookieOptions Cookie => options.Value.RefreshCookie;

    public async Task<AuthResponse> CreateAsync(IssuedTokens tokens, HttpResponse response, CancellationToken cancellationToken)
    {
        response.Cookies.Append(Cookie.Name, tokens.RefreshToken, BuildCookieOptions(tokens.RefreshTokenExpiresAt));
        var user = await auth.ToResponseAsync(tokens.User, cancellationToken);
        return new AuthResponse(tokens.AccessToken.Token, tokens.AccessToken.ExpiresAt, user);
    }

    public string? ReadRefreshToken(HttpRequest request) => request.Cookies[Cookie.Name];

    public void ClearCookie(HttpResponse response) =>
        response.Cookies.Delete(Cookie.Name, BuildCookieOptions(clock.GetUtcNow().AddDays(-1)));

    private CookieOptions BuildCookieOptions(DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = Cookie.Secure,
        SameSite = SameSiteMode.Lax,
        Domain = string.IsNullOrWhiteSpace(Cookie.Domain) ? null : Cookie.Domain,
        Path = Cookie.Path,
        Expires = expires,
        IsEssential = true,
    };
}
