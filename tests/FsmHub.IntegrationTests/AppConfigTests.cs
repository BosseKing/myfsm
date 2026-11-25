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
        Assert.Null(config.AndroidAppUrl); // appli pas encore publiée : pas de bouton de téléchargement
        Assert.Null(config.IosAppUrl);
    }

    /// <summary>Liens des stores : https seulement, sinon rien (pas de bouton vers une adresse douteuse).</summary>
    [Theory]
    [InlineData("https://play.google.com/store/apps/details?id=tn.myfsm.app", "https://play.google.com/store/apps/details?id=tn.myfsm.app")]
    [InlineData("  https://apps.apple.com/app/id123  ", "https://apps.apple.com/app/id123")]
    [InlineData("http://play.google.com/store", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Store_links_are_published_only_in_https(string? configured, string? published) =>
        Assert.Equal(published, AppConfig.HttpsOrNull(configured));

    /// <summary>Paramètre d'URL invalide (valeur d'énumération inconnue, nombre illisible) : 400, jamais 500.</summary>
    [Fact]
    public async Task Malformed_parameters_answer_400_not_500()
    {
        var api = new ApiDriver(factory);
        var admin = await api.LoginAdminAsync();
        foreach (var url in new[] { "/api/feed?type=Inconnu", "/api/resources?level=abc", "/api/admin/announcements?status=Nimporte" })
        {
            var response = await api.SendAsync(HttpMethod.Get, url, accessToken: admin.AccessToken);
            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{url} : {(int)response.StatusCode}");
        }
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
