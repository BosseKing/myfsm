using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace FsmHub.IntegrationTests.Infrastructure;

/// <summary>
/// Le serveur de test ne donne pas d'adresse au client : sans en-tête, c'est 127.0.0.1 (réseau de confiance, jamais
/// limité). Les tests du trafic choisissent l'adresse du « visiteur » avec X-Test-Client-Ip.
/// </summary>
internal sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((http, nextMiddleware) =>
        {
            http.Connection.RemoteIpAddress = IPAddress.TryParse(http.Request.Headers[Header].ToString(), out var ip) ? ip : IPAddress.Loopback;
            return nextMiddleware(http);
        });
        next(app);
    };
}
