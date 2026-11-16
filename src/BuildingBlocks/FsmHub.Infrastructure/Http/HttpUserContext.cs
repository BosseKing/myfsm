using System.Net;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Security;
using Microsoft.AspNetCore.Http;

namespace FsmHub.Infrastructure.Http;

internal sealed class HttpUserContext(IHttpContextAccessor accessor) : IUserContext
{
    private HttpContext Context => accessor.HttpContext ?? throw new InvalidOperationException("Aucune requête HTTP en cours.");

    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid UserId =>
        Guid.TryParse(Context.User.FindFirst(AppClaims.UserId)?.Value, out var id)
            ? id
            : throw new InvalidOperationException("Utilisateur non authentifié.");

    public Guid? SessionId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(AppClaims.SessionId)?.Value, out var id) ? id : null;

    public IPAddress? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress;

    public string? UserAgent
    {
        get
        {
            var ua = accessor.HttpContext?.Request.Headers.UserAgent.ToString();
            return string.IsNullOrWhiteSpace(ua) ? null : ua.Length > 512 ? ua[..512] : ua;
        }
    }
}
