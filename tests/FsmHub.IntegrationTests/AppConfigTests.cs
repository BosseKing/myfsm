using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;

namespace FsmHub.IntegrationTests;

/// <summary>Réglages publics de l'interface : le logo de la faculté est désactivé tant qu'il n'est pas configuré.</summary>
[Collection(ApiCollection.Name)]
public sealed class AppConfigTests(FsmHubApiFactory factory)
{
    [Fact]
    public async Task Faculty_branding_is_off_by_default_and_readable_without_an_account()
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/app/config");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var config = await response.Content.ReadFromJsonAsync<AppConfig>(Json.Options);
        Assert.False(config!.FsmBranding);
    }

    [Theory]
    [InlineData("mailpit", true)]
    [InlineData("localhost", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("smtp.gmail.com", false)]
    [InlineData("smtp.office365.com", false)]
    public void Tests_only_run_with_a_local_smtp(string host, bool allowed) =>
        Assert.Equal(allowed, ApiFactoryBase.IsLocalSmtp(host));
}
