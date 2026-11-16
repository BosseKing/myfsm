using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FsmHub.Modules.Identity.Application;

namespace FsmHub.IntegrationTests.Infrastructure;

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}

/// <summary>État côté « navigateur » d'un utilisateur de test : access token + cookie de refresh.</summary>
public sealed class TestSession
{
    public required string Email { get; init; }
    public required string Password { get; init; }
    public required string AccessToken { get; set; }
    public required string RefreshCookie { get; set; }
    public required CurrentUserResponse User { get; set; }
}

/// <summary>Petit client HTTP pour les scénarios (gestion manuelle du cookie de refresh).</summary>
public sealed class ApiDriver(ApiFactoryBase factory)
{
    private const string CookieName = "fsmhub_refresh";
    private readonly HttpClient _client = factory.CreateApiClient();

    public FakeEmailSender Emails => factory.Emails;

    public static string UniqueEmail(string prefix = "etu") => $"{prefix}.{Guid.NewGuid():N}@example.com";

    public static string UniqueUniversityEmail() => $"etu.{Guid.NewGuid():N}@fsm.u-monastir.tn";

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body = null, string? accessToken = null, string? refreshCookie = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json.Options);
        }

        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        if (refreshCookie is not null)
        {
            request.Headers.Add("Cookie", $"{CookieName}={refreshCookie}");
        }

        return _client.SendAsync(request);
    }

    public async Task<TestSession> RegisterAsync(Guid groupId, string? email = null, string password = "MotDePasse-123")
    {
        email ??= UniqueEmail();
        var response = await SendAsync(HttpMethod.Post, "/api/auth/register",
            new RegisterRequest("Sami", "Trabelsi", email, password, password, groupId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ToSessionAsync(response, email, password);
    }

    public async Task<TestSession> LoginAsync(string email, string password)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/login", new LoginRequest(email, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ToSessionAsync(response, email, password);
    }

    public Task<TestSession> LoginAdminAsync() => LoginAsync(ApiFactoryBase.AdminEmail, factory.AdminPassword);

    /// <summary>Vérification complète par code universitaire ; met à jour les tokens de la session.</summary>
    public async Task VerifyWithUniversityEmailAsync(TestSession session)
    {
        var universityEmail = UniqueUniversityEmail();
        var send = await SendAsync(HttpMethod.Post, "/api/verification/university-email",
            new StartUniversityVerificationRequest(universityEmail), session.AccessToken);
        Assert.Equal(HttpStatusCode.Accepted, send.StatusCode);

        var code = await Emails.WaitForCodeAsync(universityEmail);
        var confirm = await SendAsync(HttpMethod.Post, "/api/verification/university-email/confirm",
            new ConfirmUniversityVerificationRequest(code), session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        await UpdateSessionAsync(session, confirm);
    }

    public async Task<HttpResponseMessage> RefreshAsync(TestSession session)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/auth/refresh", refreshCookie: session.RefreshCookie);
        if (response.IsSuccessStatusCode)
        {
            await UpdateSessionAsync(session, response);
        }

        return response;
    }

    public async Task<CurrentUserResponse> GetMeAsync(TestSession session)
    {
        var response = await SendAsync(HttpMethod.Get, "/api/auth/me", accessToken: session.AccessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CurrentUserResponse>(Json.Options))!;
    }

    public static async Task UpdateSessionAsync(TestSession session, HttpResponseMessage response)
    {
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json.Options))!;
        session.AccessToken = auth.AccessToken;
        session.User = auth.User;
        session.RefreshCookie = ReadRefreshCookie(response) ?? throw new InvalidOperationException("Cookie de refresh absent.");
    }

    public static string? ReadRefreshCookie(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            return null;
        }

        foreach (var cookie in cookies)
        {
            if (cookie.StartsWith(CookieName + "=", StringComparison.Ordinal))
            {
                var value = cookie[(CookieName.Length + 1)..].Split(';')[0];
                return string.IsNullOrEmpty(value) ? null : value;
            }
        }

        return null;
    }

    private static async Task<TestSession> ToSessionAsync(HttpResponseMessage response, string email, string password)
    {
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(Json.Options))!;
        return new TestSession
        {
            Email = email,
            Password = password,
            AccessToken = auth.AccessToken,
            User = auth.User,
            RefreshCookie = ReadRefreshCookie(response) ?? throw new InvalidOperationException("Cookie de refresh absent."),
        };
    }
}
