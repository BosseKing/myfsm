using System.ComponentModel.DataAnnotations;
using System.Text;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.Modules.Identity.Domain;
using FsmHub.SharedKernel.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FsmHub.Modules.Identity.Infrastructure.Security;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    [Required] public string Issuer { get; set; } = "fsmhub-api";
    [Required] public string Audience { get; set; } = "fsmhub";

    /// <summary>Clé HMAC-SHA256 de signature (au moins 32 caractères aléatoires).</summary>
    [Required, MinLength(32)] public string SigningKey { get; set; } = string.Empty;

    internal SymmetricSecurityKey GetSecurityKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

internal sealed class JwtAccessTokenIssuer(
    IOptions<JwtOptions> jwtOptions,
    IOptions<AuthOptions> authOptions,
    TimeProvider clock) : IAccessTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(User user, Guid sessionId)
    {
        var jwt = jwtOptions.Value;
        var now = clock.GetUtcNow();
        var expires = now + authOptions.Value.AccessTokenLifetime;

        var claims = new Dictionary<string, object>
        {
            [AppClaims.UserId] = user.Id.ToString(),
            [AppClaims.SessionId] = sessionId.ToString(),
            [AppClaims.Role] = user.Role.ToString(),
            [AppClaims.Email] = user.Email,
            [AppClaims.Name] = $"{user.FirstName} {user.LastName}",
            [AppClaims.Verified] = user.IsVerified ? "true" : "false",
            [AppClaims.MustReselectGroup] = user.MustReselectGroup ? "true" : "false",
            [AppClaims.MustChangePassword] = user.MustChangePassword ? "true" : "false",
        };
        if (user.GroupId is { } groupId)
        {
            claims[AppClaims.GroupId] = groupId.ToString();
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(jwt.GetSecurityKey(), SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, expires);
    }
}
