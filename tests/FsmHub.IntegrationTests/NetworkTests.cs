using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Interactions.Domain;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Network.Domain;
using FsmHub.Modules.Network.Infrastructure;
using FsmHub.SharedKernel.Moderation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace FsmHub.IntegrationTests;

/// <summary>Réseau : profils, connexions, blocages, publications, modération et cas limites de la spécification.</summary>
[Collection(ApiCollection.Name)]
public sealed class NetworkTests(FsmHubApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _admin = string.Empty;

    public async ValueTask InitializeAsync() => _admin = (await _api.LoginAdminAsync()).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Aides ----------

    /// <summary>Étudiant vérifié avec un nom unique (adresse de profil et recherche sans ambiguïté).</summary>
    private async Task<TestSession> StudentAsync(string className = "LEEA1TD1TP1")
    {
        var email = ApiDriver.UniqueEmail();
        var lastName = "Net" + Guid.NewGuid().ToString("N")[..8];
        var register = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
            new FsmHub.Modules.Identity.Application.RegisterRequest("Nour", lastName, email, "MotDePasse-123", "MotDePasse-123", factory.GroupIds[className]));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var session = await _api.LoginAsync(email, "MotDePasse-123");
        await _api.VerifyWithUniversityEmailAsync(session);
        return session;
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) => _api.SendAsync(method, url, body, token);

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private async Task<T> GetAsync<T>(string url, string token) => await OkAsync<T>(await Send(HttpMethod.Get, url, token));

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString();

    private async Task<ProfileView> MeAsync(TestSession s) => await GetAsync<ProfileView>("/api/me/profile", s.AccessToken);

    private async Task<string> HandleAsync(TestSession s) => (await MeAsync(s)).Handle;

    private async Task ConnectAsync(TestSession a, TestSession b)
    {
        var sent = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null)));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/connections/requests/{sent.RequestId}/accept", b.AccessToken)).StatusCode);
    }

    private async Task<NetworkPost> PostAsync(TestSession s, string body, NetworkVisibility visibility = NetworkVisibility.Fsm) =>
        await OkAsync<NetworkPost>(await Send(HttpMethod.Post, "/api/network/posts", s.AccessToken, new NetworkPostRequest(body, visibility, null, null)));

    // Commentaires et signalements : moteur d'interactions.
    private static ContentRef PostRef(Guid id) => new("Network", "Publication", id);

    private Task<HttpResponseMessage> CommentAsync(TestSession s, Guid postId, string body, Guid? parentId = null) =>
        Send(HttpMethod.Post, "/api/interactions/comments", s.AccessToken, new NewCommentRequest(PostRef(postId), body, parentId));

    private async Task<InteractionComment> CommentOkAsync(TestSession s, Guid postId, string body, Guid? parentId = null) =>
        (await OkAsync<InteractionThread>(await CommentAsync(s, postId, body, parentId))).Comments.Where(c => c.IsMine && c.Body == body).OrderBy(c => c.CreatedAt).Last();

    private async Task<InteractionThread?> ThreadAsync(TestSession s, Guid postId) =>
        (await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", s.AccessToken, new ThreadsRequest([PostRef(postId)])))).SingleOrDefault();

    private Task<HttpResponseMessage> ReportAsync(TestSession s, string type, Guid id) =>
        Send(HttpMethod.Post, "/api/interactions/reports", s.AccessToken, new InteractionContentReport(new ContentRef("Network", type, id), ReportReason.Inapproprie, null));

    private async Task<List<NetworkPost>> NetworkFeedAsync(TestSession s) =>
        (await GetAsync<FeedPage>("/api/feed?type=Reseau", s.AccessToken)).Items.Select(i => i.NetworkPost).OfType<NetworkPost>().ToList();

    private async Task AgeVerificationAsync(TestSession s)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await db.Users.Where(u => u.Id == s.User.Id).ExecuteUpdateAsync(x => x.SetProperty(u => u.VerifiedAt, DateTimeOffset.UtcNow.AddDays(-3)));
    }

    private static byte[] Png(int width = 300, int height = 300)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Coral);
        }

        using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private async Task<HttpResponseMessage> UploadAsync(string url, string token, byte[] content)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "photo.png");
        using var client = factory.CreateApiClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    // ---------- Blocage ----------

    [Fact]
    public async Task Blocking_hides_everything_in_both_directions_and_unblocking_restores_the_profile()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var c = await StudentAsync();
        await ConnectAsync(a, b);
        var postA = await PostAsync(a, "Publication de A");
        var postB = await PostAsync(b, "Publication de B");
        var postC = await PostAsync(c, "Publication de C");
        await CommentOkAsync(a, postC.Id, "Commentaire de A");
        var announcement = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest("Info", "Texte", AnnouncementCategory.Information, [new TargetRequest(TargetKind.Fac, null, null, null, null, null)], null, false, null, null)));
        await OkAsync<InteractionThread>(await Send(HttpMethod.Post, "/api/interactions/comments", a.AccessToken,
            new NewCommentRequest(new ContentRef("Announcements", "Annonce", announcement.Announcement.Id), "Sous l'annonce", null)));
        Assert.Contains(await NetworkFeedAsync(b), p => p.Id == postA.Id);
        var handleA = await HandleAsync(a);
        var handleB = await HandleAsync(b);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, $"/api/blocks/{a.User.Id}", b.AccessToken)).StatusCode);

        // Fil, publication, commentaires, profil : dans les deux sens.
        Assert.DoesNotContain(await NetworkFeedAsync(b), p => p.Id == postA.Id);
        Assert.DoesNotContain(await NetworkFeedAsync(a), p => p.Id == postB.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/network/posts/{postA.Id}", b.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/network/posts/{postB.Id}", a.AccessToken)).StatusCode);
        Assert.Empty((await ThreadAsync(b, postC.Id))!.Comments);
        Assert.Single((await ThreadAsync(c, postC.Id))!.Comments);
        Assert.Empty((await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", b.AccessToken,
            new ThreadsRequest([new ContentRef("Announcements", "Annonce", announcement.Announcement.Id)])))).Single().Comments);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/profiles/{handleA}", b.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/profiles/{handleB}", a.AccessToken)).StatusCode);

        // Connexion supprimée, aucune demande possible dans un sens comme dans l'autre.
        Assert.DoesNotContain(await GetAsync<List<ConnectionDto>>("/api/connections", a.AccessToken), x => x.Person.UserId == b.User.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null))).StatusCode);

        // Recherche et suggestions.
        var meA = await _api.GetMeAsync(a);
        var search = await GetAsync<List<UserSearchResult>>($"/api/users/search?q={meA.LastName}", b.AccessToken);
        Assert.DoesNotContain(search, u => u.UserId == a.User.Id);
        Assert.DoesNotContain(await GetAsync<List<SuggestionDto>>("/api/connections/suggestions", b.AccessToken), s => s.Person.UserId == a.User.Id);
        Assert.DoesNotContain(await GetAsync<List<SuggestionDto>>("/api/connections/suggestions", a.AccessToken), s => s.Person.UserId == b.User.Id);

        // Débloquer : le profil revient (la connexion, elle, est perdue).
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/blocks/{a.User.Id}", b.AccessToken)).StatusCode);
        var profile = await GetAsync<ProfileView>($"/api/profiles/{handleA}", b.AccessToken);
        Assert.Equal(Relation.Aucune, profile.Relation);
        Assert.Contains(await NetworkFeedAsync(b), p => p.Id == postA.Id);
    }

    [Fact]
    public async Task Blocked_members_are_listed_without_profile_link()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var club = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", owner.AccessToken,
            new CommunityRequest("Club " + Guid.NewGuid().ToString("N")[..6], "Club.", null, FsmHub.Modules.Communities.Domain.ClubCategory.Culture, "club@example.com", null)));
        var group = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{club.Community.Id}/approve", _admin));
        var people = await GetAsync<List<PersonDto>>($"/api/communities/{group.Community.Id}/people", member.AccessToken);
        Assert.NotNull(people.Single(p => p.UserId == owner.User.Id).Handle);

        await Send(HttpMethod.Put, $"/api/blocks/{owner.User.Id}", member.AccessToken);
        people = await GetAsync<List<PersonDto>>($"/api/communities/{group.Community.Id}/people", member.AccessToken);
        Assert.Null(people.Single(p => p.UserId == owner.User.Id).Handle);
    }

    // ---------- Connexions ----------

    [Fact]
    public async Task A_removed_connection_hides_connections_only_posts_immediately()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        await ConnectAsync(a, b);
        var post = await PostAsync(a, "Pour mes connexions", NetworkVisibility.Connexions);
        Assert.Contains(await NetworkFeedAsync(b), p => p.Id == post.Id);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/network/posts/{post.Id}", b.AccessToken)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/connections/{a.User.Id}", b.AccessToken)).StatusCode);

        Assert.DoesNotContain(await NetworkFeedAsync(b), p => p.Id == post.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/network/posts/{post.Id}", b.AccessToken)).StatusCode);
        Assert.Equal(0, (await GetAsync<ProfileView>($"/api/profiles/{await HandleAsync(a)}", b.AccessToken)).PostCount);
    }

    [Fact]
    public async Task Crossed_requests_make_a_single_connection()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var first = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, "Salut !")));
        Assert.False(first.Connected);
        // Doublon : même demande, rien de plus.
        var again = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null)));
        Assert.Equal(first.RequestId, again.RequestId);

        var crossed = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null)));
        Assert.True(crossed.Connected);
        Assert.Single(await GetAsync<List<ConnectionDto>>("/api/connections", a.AccessToken), x => x.Person.UserId == b.User.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null))).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NetworkDbContext>();
        var (low, high) = NetworkRules.Pair(a.User.Id, b.User.Id);
        Assert.Equal(1, await db.Connections.CountAsync(c => c.UserA == low && c.UserB == high));
    }

    [Fact]
    public async Task Ignore_hides_the_request_from_the_recipient_only_and_decline_starts_a_30_day_cooldown()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var sent = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, "Coucou")));
        var received = await GetAsync<List<RequestDto>>("/api/connections/requests?direction=Recues", b.AccessToken);
        Assert.Equal("Coucou", received.Single(r => r.Id == sent.RequestId).Message);

        await Send(HttpMethod.Post, $"/api/connections/requests/{sent.RequestId}/ignore", b.AccessToken);
        Assert.DoesNotContain(await GetAsync<List<RequestDto>>("/api/connections/requests?direction=Recues", b.AccessToken), r => r.Id == sent.RequestId);
        Assert.Contains(await GetAsync<List<RequestDto>>("/api/connections/requests?direction=Envoyees", a.AccessToken), r => r.Id == sent.RequestId);
        Assert.Equal(Relation.DemandeEnvoyee, (await GetAsync<ProfileView>($"/api/profiles/{await HandleAsync(b)}", a.AccessToken)).Relation);

        // Retirer puis renvoyer, refuser : 30 jours d'attente.
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/connections/requests/{sent.RequestId}", a.AccessToken)).StatusCode);
        var second = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null)));
        await Send(HttpMethod.Post, $"/api/connections/requests/{second.RequestId}/decline", b.AccessToken);
        var retry = await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null));
        Assert.Equal(HttpStatusCode.TooManyRequests, retry.StatusCode);
        Assert.Equal("decline_cooldown", await CodeAsync(retry));
        var profile = await GetAsync<ProfileView>($"/api/profiles/{await HandleAsync(b)}", a.AccessToken);
        Assert.False(profile.CanRequest);
        Assert.Equal("cooldown", profile.CannotRequestReason);
        // L'autre sens reste possible.
        Assert.True((await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null)))).RequestId is not null);
    }

    [Fact]
    public async Task Request_limits_are_50_per_day_and_300_pending()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NetworkDbContext>();
            for (var i = 0; i < NetworkLimits.RequestsPerDay; i++)
            {
                var other = Guid.NewGuid();
                var (low, high) = NetworkRules.Pair(a.User.Id, other);
                db.Requests.Add(new ConnectionRequest { Id = Guid.NewGuid(), SenderId = a.User.Id, RecipientId = other, PairLow = low, PairHigh = high, Status = RequestStatus.Retiree, CreatedAt = DateTimeOffset.UtcNow.AddHours(-1) });
            }

            await db.SaveChangesAsync();
        }

        var daily = await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null));
        Assert.Equal("daily_request_limit", await CodeAsync(daily));

        var c = await StudentAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NetworkDbContext>();
            for (var i = 0; i < NetworkLimits.PendingMax; i++)
            {
                var other = Guid.NewGuid();
                var (low, high) = NetworkRules.Pair(c.User.Id, other);
                db.Requests.Add(new ConnectionRequest { Id = Guid.NewGuid(), SenderId = c.User.Id, RecipientId = other, PairLow = low, PairHigh = high, Status = RequestStatus.EnAttente, CreatedAt = DateTimeOffset.UtcNow.AddDays(-2) });
            }

            await db.SaveChangesAsync();
        }

        var pending = await Send(HttpMethod.Post, "/api/connections/requests", c.AccessToken, new SendRequest(b.User.Id, null));
        Assert.Equal("pending_limit", await CodeAsync(pending));
    }

    // ---------- Confidentialité ----------

    [Fact]
    public async Task A_privacy_change_applies_immediately()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var stranger = await StudentAsync();
        await ConnectAsync(a, b);
        var handleA = await HandleAsync(a);
        Assert.NotNull((await GetAsync<ProfileView>($"/api/profiles/{handleA}", stranger.AccessToken)).ConnectionCount);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/profiles/{handleA}/connections", stranger.AccessToken)).StatusCode);

        await OkAsync<ProfileView>(await Send(HttpMethod.Put, "/api/me/profile/privacy", a.AccessToken,
            new PrivacyRequest(RequestPolicy.ConnexionsDeMesConnexions, ConnectionsVisibility.MesConnexions)));

        Assert.Null((await GetAsync<ProfileView>($"/api/profiles/{handleA}", stranger.AccessToken)).ConnectionCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/profiles/{handleA}/connections", stranger.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/profiles/{handleA}/connections", b.AccessToken)).StatusCode);
        var refused = await Send(HttpMethod.Post, "/api/connections/requests", stranger.AccessToken, new SendRequest(a.User.Id, null));
        Assert.Equal("request_not_allowed", await CodeAsync(refused));
        Assert.Equal("policy", (await GetAsync<ProfileView>($"/api/profiles/{handleA}", stranger.AccessToken)).CannotRequestReason);

        // Une connexion en commun suffit.
        await ConnectAsync(stranger, b);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/connections/requests", stranger.AccessToken, new SendRequest(a.User.Id, null))).StatusCode);
    }

    [Fact]
    public async Task Only_me_shows_the_mutual_count_without_names_or_photos()
    {
        var a = await StudentAsync();
        var viewer = await StudentAsync();
        var common = await StudentAsync();
        await ConnectAsync(a, common);
        await ConnectAsync(viewer, common);
        var handleA = await HandleAsync(a);

        var visible = await GetAsync<ProfileView>($"/api/profiles/{handleA}", viewer.AccessToken);
        Assert.Equal(1, visible.MutualCount);
        Assert.Single(visible.Mutual, p => p.UserId == common.User.Id);

        await Send(HttpMethod.Put, "/api/me/profile/privacy", a.AccessToken, new PrivacyRequest(RequestPolicy.TousLesComptes, ConnectionsVisibility.MoiSeul));
        var hidden = await GetAsync<ProfileView>($"/api/profiles/{handleA}", viewer.AccessToken);
        Assert.Equal(1, hidden.MutualCount);
        Assert.Empty(hidden.Mutual);
        Assert.Null(hidden.ConnectionCount);
        Assert.False(hidden.CanSeeConnections);
    }

    // ---------- Comptes suspendus ----------

    [Fact]
    public async Task A_suspended_account_has_no_profile_but_keeps_its_connections_for_reactivation()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        await ConnectAsync(a, b);
        var post = await PostAsync(a, "Avant la suspension");
        var handleA = await HandleAsync(a);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/admin/users/{a.User.Id}/suspend", _admin)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/profiles/{handleA}", b.AccessToken)).StatusCode);
        Assert.DoesNotContain(await NetworkFeedAsync(b), p => p.Id == post.Id);
        Assert.DoesNotContain(await GetAsync<List<ConnectionDto>>("/api/connections", b.AccessToken), c => c.Person.UserId == a.User.Id && c.Person.Handle is not null);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/admin/users/{a.User.Id}/reactivate", _admin)).StatusCode);
        Assert.Equal(Relation.Connecte, (await GetAsync<ProfileView>($"/api/profiles/{handleA}", b.AccessToken)).Relation);
    }

    // ---------- Publications ----------

    [Fact]
    public async Task Posts_likes_comments_and_edits()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var post = await PostAsync(a, "**Bonjour** la FSM");
        Assert.Equal(NetworkVisibility.Fsm, post.Visibility);

        var like = await OkAsync<LikeState>(await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", b.AccessToken));
        Assert.Equal(new LikeState(1, true), like);
        await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", b.AccessToken); // double clic
        Assert.Single(await GetAsync<List<PersonCard>>($"/api/network/posts/{post.Id}/likes", a.AccessToken), p => p.UserId == b.User.Id);

        var comment = await CommentOkAsync(b, post.Id, "Salut");
        var reply = await CommentOkAsync(a, post.Id, "Merci", comment.Id);
        Assert.Equal(comment.Id, reply.ParentId);

        var edited = await OkAsync<NetworkPost>(await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}", a.AccessToken, new NetworkPostRequest("Bonjour (modifiée)", NetworkVisibility.Fsm, null, "https://youtu.be/dQw4w9WgXcQ")));
        Assert.NotNull(edited.EditedAt);
        Assert.Equal("YouTube", edited.Video!.Source);
        Assert.Equal(2, edited.CommentCount);

        await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/comments-enabled", a.AccessToken, new NetworkCommentsEnabledRequest(false));
        Assert.Equal("comments_closed", await CodeAsync(await CommentAsync(b, post.Id, "Encore")));

        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}", b.AccessToken, new NetworkPostRequest("Piratée", NetworkVisibility.Fsm, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, "/api/network/posts", a.AccessToken, new NetworkPostRequest("", NetworkVisibility.Fsm, null, null))).StatusCode);
        Assert.Equal("invalid_video", await CodeAsync(await Send(HttpMethod.Post, "/api/network/posts", a.AccessToken, new NetworkPostRequest("Vidéo", NetworkVisibility.Fsm, null, "https://vimeo.com/1"))));

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/network/posts/{post.Id}", a.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/network/posts/{post.Id}", b.AccessToken)).StatusCode);
    }

    /// <summary>
    /// Commentaires du réseau par le moteur d'interactions : l'auteur de la publication supprime les commentaires des
    /// autres sans les modérer ; masqué au 3e signalement ; file et décision réservées à l'administration ; compteur
    /// de la publication tenu à jour ; 30 commentaires par heure au plus.
    /// </summary>
    [Fact]
    public async Task Network_comments_go_through_the_interactions_engine()
    {
        var author = await StudentAsync();
        var commenter = await StudentAsync();
        var other = await StudentAsync();
        var post = await PostAsync(author, "Avis sur le cours ?");

        var first = await CommentOkAsync(commenter, post.Id, "Très bien");
        var second = await CommentOkAsync(other, post.Id, "Hors sujet");
        var forAuthor = (await ThreadAsync(author, post.Id))!;
        Assert.True(forAuthor.Comments.Single(c => c.Id == second.Id).CanDelete);
        Assert.False(forAuthor.CanModerate);
        Assert.False((await ThreadAsync(other, post.Id))!.Comments.Single(c => c.Id == first.Id).CanDelete);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"/api/interactions/comments/{first.Id}", other.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, $"/api/interactions/comments/{second.Id}", author.AccessToken)).StatusCode);
        Assert.Equal(1, (await GetAsync<NetworkPost>($"/api/network/posts/{post.Id}", author.AccessToken)).CommentCount);

        // Masqué au 3e signalement : file de l'administration (pas de l'auteur de la publication).
        for (var i = 0; i < ModerationRules.ReportsToHide; i++)
        {
            var reporter = await StudentAsync();
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{first.Id}/reports", reporter.AccessToken,
                new InteractionReportRequest(ReportReason.Inapproprie, null))).StatusCode);
        }

        Assert.Null((await ThreadAsync(other, post.Id))!.Comments.Single(c => c.Id == first.Id).Body);
        Assert.Equal(0, (await GetAsync<NetworkPost>($"/api/network/posts/{post.Id}", author.AccessToken)).CommentCount);
        Assert.Empty(await GetAsync<List<CommentQueueItem>>("/api/interactions/comments/queue?module=Network", author.AccessToken));
        Assert.Contains(await GetAsync<List<CommentQueueItem>>("/api/interactions/comments/queue?module=Network", _admin), q => q.Comment.Id == first.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{first.Id}/moderation/restore", _admin,
            new CommentDecisionRequest(null, "Rien de grave"))).StatusCode);
        Assert.Equal(1, (await GetAsync<NetworkPost>($"/api/network/posts/{post.Id}", author.AccessToken)).CommentCount);
        Assert.Contains(await GetAsync<List<NetworkModerationLogDto>>("/api/moderation/network/log", _admin),
            l => l.TargetId == first.Id && l.TargetType == InteractionRules.CommentType && l.Action == "Retablissement");

        // 30 commentaires par heure au plus (limite jusqu'ici non testée dans le réseau).
        var talkative = await StudentAsync();
        for (var i = 0; i < InteractionRules.CommentsPerHour; i++)
        {
            await CommentOkAsync(talkative, post.Id, $"Message {i}");
        }

        Assert.Equal("comment_rate_limited", await CodeAsync(await CommentAsync(talkative, post.Id, "Un de trop")));
    }

    /// <summary>
    /// Un seul état « Supprimé », mais on garde qui l'a supprimé : l'auteur, l'auteur de la publication ou la modération.
    /// Retiré par la modération : son auteur le voit encore, avec le motif ; les autres ne le voient plus.
    /// </summary>
    [Fact]
    public async Task A_comment_removed_by_moderation_shows_the_reason_to_its_author_only()
    {
        var author = await StudentAsync();
        var commenter = await StudentAsync();
        var reader = await StudentAsync();
        var post = await PostAsync(author, "Débat du jour");
        var byModeration = await CommentOkAsync(commenter, post.Id, "Propos injurieux");
        var byPostAuthor = await CommentOkAsync(commenter, post.Id, "Hors sujet");
        var byHimself = await CommentOkAsync(commenter, post.Id, "Doublon");

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{byModeration.Id}/moderation/remove", _admin,
            new CommentDecisionRequest(ReportReason.Inapproprie, "Insulte envers un enseignant"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, $"/api/interactions/comments/{byPostAuthor.Id}", author.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, $"/api/interactions/comments/{byHimself.Id}", commenter.AccessToken)).StatusCode);

        var mine = (await ThreadAsync(commenter, post.Id))!.Comments;
        var removed = Assert.Single(mine);
        Assert.Equal((byModeration.Id, InteractionCommentStatus.Supprime, CommentDeletedBy.Moderation, "Insulte envers un enseignant"),
            (removed.Id, removed.Status, removed.DeletedBy, removed.RemovalReason));
        Assert.Null(removed.Body);
        Assert.False(removed.CanDelete);
        Assert.Empty((await ThreadAsync(reader, post.Id))!.Comments);
        Assert.Empty((await ThreadAsync(author, post.Id))!.Comments);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FsmHub.Modules.Interactions.Infrastructure.InteractionsDbContext>();
        var deletedBy = await db.Comments.Where(c => c.ContentId == post.Id).ToDictionaryAsync(c => c.Id, c => c.DeletedBy);
        Assert.Equal(CommentDeletedBy.AuteurContenu, deletedBy[byPostAuthor.Id]);
        Assert.Equal(CommentDeletedBy.Auteur, deletedBy[byHimself.Id]);
    }

    /// <summary>
    /// Revue de sécurité : bloquer l'administration ne soustrait pas un commentaire à la modération ; un retrait exige
    /// un motif ; 30 signalements par heure au plus (anti-inondation des files).
    /// </summary>
    [Fact]
    public async Task Blocking_the_admin_does_not_escape_moderation_and_reports_are_rate_limited()
    {
        var author = await StudentAsync();
        var troll = await StudentAsync();
        var post = await PostAsync(author, "Sujet du jour");
        var insult = await CommentOkAsync(troll, post.Id, "Insulte");
        var adminId = (await _api.LoginAdminAsync()).User.Id;
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, $"/api/blocks/{adminId}", troll.AccessToken)).StatusCode);

        var forAdmin = await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", _admin, new ThreadsRequest([PostRef(post.Id)])));
        Assert.Contains(forAdmin.Single().Comments, c => c.Id == insult.Id);
        Assert.Equal("note_required", await CodeAsync(await Send(HttpMethod.Post, $"/api/interactions/comments/{insult.Id}/moderation/remove", _admin,
            new CommentDecisionRequest(null, null))));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{insult.Id}/moderation/remove", _admin,
            new CommentDecisionRequest(ReportReason.Inapproprie, "Insulte"))).StatusCode);

        // 30 signalements par heure et par module au plus.
        var reporter = await StudentAsync();
        var targets = new List<Guid>();
        foreach (var writer in new[] { await StudentAsync(), await StudentAsync() })
        {
            for (var i = 0; i < 16; i++)
            {
                targets.Add((await CommentOkAsync(writer, post.Id, $"Commentaire {i}")).Id);
            }
        }

        for (var i = 0; i < InteractionRules.ReportsPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{targets[i]}/reports", reporter.AccessToken,
                new InteractionReportRequest(ReportReason.HorsSujet, null))).StatusCode);
        }

        Assert.Equal("report_rate_limited", await CodeAsync(await Send(HttpMethod.Post, $"/api/interactions/comments/{targets[^1]}/reports", reporter.AccessToken,
            new InteractionReportRequest(ReportReason.HorsSujet, null))));
    }

    [Fact]
    public async Task Profiles_are_reported_once_never_by_their_owner_and_never_hidden_automatically()
    {
        var owner = await StudentAsync();
        var reader = await StudentAsync();
        Assert.Equal("own_content", await CodeAsync(await ReportAsync(owner, "Profil", owner.User.Id)));
        Assert.Equal(HttpStatusCode.NoContent, (await ReportAsync(reader, "Profil", owner.User.Id)).StatusCode);
        Assert.Equal("already_reported", await CodeAsync(await ReportAsync(reader, "Profil", owner.User.Id)));
        Assert.True((await GetAsync<ProfileView>($"/api/profiles/{await HandleAsync(owner)}", reader.AccessToken)).ReportedByMe);
        for (var i = 0; i < ModerationRules.ReportsToHide; i++)
        {
            await ReportAsync(await StudentAsync(), "Profil", owner.User.Id);
        }

        Assert.Equal(4, (await GetAsync<List<NetworkReportedItem>>("/api/moderation/network", _admin)).Single(q => q.TargetId == owner.User.Id).ReportCount);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/profiles/{await HandleAsync(owner)}", reader.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task A_masked_post_is_invisible_everywhere_except_to_its_author_and_the_admin()
    {
        var author = await StudentAsync();
        var reader = await StudentAsync();
        var post = await PostAsync(author, "Contenu douteux");
        for (var i = 0; i < ModerationRules.ReportsToHide; i++)
        {
            var reporter = await StudentAsync();
            Assert.Equal(HttpStatusCode.NoContent, (await ReportAsync(reporter, "Publication", post.Id)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/network/posts/{post.Id}", reader.AccessToken)).StatusCode);
        Assert.DoesNotContain(await NetworkFeedAsync(reader), p => p.Id == post.Id);
        var handle = await HandleAsync(author);
        Assert.DoesNotContain((await GetAsync<ProfilePostsPage>($"/api/profiles/{handle}/posts", reader.AccessToken)).Items, p => p.Id == post.Id);

        Assert.Equal(NetworkPostStatus.Masquee, (await GetAsync<NetworkPost>($"/api/network/posts/{post.Id}", author.AccessToken)).Status);
        Assert.Equal(NetworkPostStatus.Masquee, (await GetAsync<NetworkPost>($"/api/network/posts/{post.Id}", _admin)).Status);
        var queue = await GetAsync<List<NetworkReportedItem>>("/api/moderation/network", _admin);
        Assert.Equal(3, queue.Single(q => q.TargetId == post.Id).ReportCount);

        // L'administration remet la publication (tracé).
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/moderation/network/Publication/{post.Id}/restore", _admin, new ModerationDecision("Rien d'anormal"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/network/posts/{post.Id}", reader.AccessToken)).StatusCode);
        var log = await GetAsync<List<NetworkModerationLogDto>>("/api/moderation/network/log", _admin);
        Assert.Contains(log, l => l.TargetId == post.Id && l.Action == "MasquageAutomatique");
        Assert.Contains(log, l => l.TargetId == post.Id && l.Action == "Retablissement" && l.Note == "Rien d'anormal");
        Assert.DoesNotContain(await GetAsync<List<NetworkReportedItem>>("/api/moderation/network", _admin), q => q.TargetId == post.Id);
    }

    [Fact]
    public async Task New_accounts_post_3_times_a_day_and_others_10_times_an_hour()
    {
        var fresh = await StudentAsync();
        for (var i = 0; i < NetworkLimits.NewAccountPostsPerDay; i++)
        {
            await PostAsync(fresh, $"Publication {i}");
        }

        Assert.Equal("new_account_limit", await CodeAsync(await Send(HttpMethod.Post, "/api/network/posts", fresh.AccessToken, new NetworkPostRequest("Une de trop", NetworkVisibility.Fsm, null, null))));

        var old = await StudentAsync();
        await AgeVerificationAsync(old);
        for (var i = 0; i < NetworkLimits.PostsPerHour; i++)
        {
            await PostAsync(old, $"Publication {i}");
        }

        Assert.Equal("post_rate_limited", await CodeAsync(await Send(HttpMethod.Post, "/api/network/posts", old.AccessToken, new NetworkPostRequest("Une de trop", NetworkVisibility.Fsm, null, null))));

        // Compté en base sur l'heure glissante : supprimer ses publications ne remet pas le compteur à zéro.
        foreach (var p in (await GetAsync<ProfilePostsPage>($"/api/profiles/{await HandleAsync(old)}/posts", old.AccessToken)).Items)
        {
            await Send(HttpMethod.Delete, $"/api/network/posts/{p.Id}", old.AccessToken);
        }

        Assert.Equal("post_rate_limited", await CodeAsync(await Send(HttpMethod.Post, "/api/network/posts", old.AccessToken, new NetworkPostRequest("Encore une", NetworkVisibility.Fsm, null, null))));
    }

    [Fact]
    public async Task A_posting_suspension_keeps_read_access()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var post = await PostAsync(b, "Publication de B");
        await OkAsync<PostingSuspensionDto>(await Send(HttpMethod.Post, $"/api/admin/users/{a.User.Id}/posting-suspension", _admin,
            new PostingSuspensionRequest(DateTimeOffset.UtcNow.AddDays(7), "Spam")));

        Assert.Equal("posting_suspended", await CodeAsync(await Send(HttpMethod.Post, "/api/network/posts", a.AccessToken, new NetworkPostRequest("Test", NetworkVisibility.Fsm, null, null))));
        Assert.Equal("posting_suspended", await CodeAsync(await CommentAsync(a, post.Id, "Test")));
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/network/posts/{post.Id}", a.AccessToken)).StatusCode);
        Assert.Contains(await NetworkFeedAsync(a), p => p.Id == post.Id);
        Assert.NotNull((await MeAsync(a)).PostingBan);
        Assert.Contains(await GetAsync<List<PostingSuspensionDto>>("/api/admin/network/suspensions", _admin), s => s.UserId == a.User.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/admin/users/{a.User.Id}/posting-suspension", _admin)).StatusCode);
        await PostAsync(a, "De retour");
    }

    // ---------- Profil ----------

    [Fact]
    public async Task Profile_links_are_https_only_and_tags_limited_to_15()
    {
        var a = await StudentAsync();
        var ok = await OkAsync<ProfileView>(await Send(HttpMethod.Put, "/api/me/profile", a.AccessToken,
            new ProfileRequest("Étudiante en LEEA.", ["Python", "python", "Électronique"], "https://www.linkedin.com/in/nour", "https://github.com/nour", "https://nour.dev")));
        Assert.Equal(["Python", "Électronique"], ok.Tags);
        Assert.Equal("LEEA · 1re année", ok.ClassLabel);

        Assert.Equal("invalid_website", await CodeAsync(await Send(HttpMethod.Put, "/api/me/profile", a.AccessToken, new ProfileRequest(null, null, null, null, "http://nour.dev"))));
        Assert.Equal("invalid_github", await CodeAsync(await Send(HttpMethod.Put, "/api/me/profile", a.AccessToken, new ProfileRequest(null, null, null, "https://gitlab.com/nour", null))));
        Assert.Equal("invalid_tags", await CodeAsync(await Send(HttpMethod.Put, "/api/me/profile", a.AccessToken,
            new ProfileRequest(null, Enumerable.Range(1, 16).Select(i => $"T{i}").ToList(), null, null, null))));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Put, "/api/me/profile", a.AccessToken, new ProfileRequest(new string('x', 301), null, null, null, null))).StatusCode);
    }

    [Fact]
    public async Task Groups_never_appear_on_a_profile_and_unverified_accounts_cannot_see_profiles()
    {
        var a = await StudentAsync();
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/groups", a.AccessToken,
            new CommunityRequest("Secret " + Guid.NewGuid().ToString("N")[..6], "Groupe.", null, null, null, FsmHub.Modules.Communities.Domain.GroupVisibility.Visible)));
        var reader = await StudentAsync();
        var profile = await GetAsync<ProfileView>($"/api/profiles/{await HandleAsync(a)}", reader.AccessToken);
        Assert.Empty(profile.Clubs);
        Assert.Equal(0, profile.ResourceCount);

        var unverified = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/profiles/{await HandleAsync(a)}", unverified.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Photos_need_the_media_cookie_and_change_address_when_replaced()
    {
        var a = await StudentAsync();
        var first = await OkAsync<ProfileView>(await UploadAsync("/api/me/profile/avatar", a.AccessToken, Png(800, 600)));
        Assert.StartsWith("/media/avatars/", first.AvatarUrl);
        Assert.Contains(factory.Storage.Objects.Keys, k => k == "network" + first.AvatarUrl![6..]);

        using var client = factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(first.AvatarUrl)).StatusCode);

        using var session = new HttpRequestMessage(HttpMethod.Post, "/api/media/session");
        session.Headers.Authorization = new AuthenticationHeaderValue("Bearer", a.AccessToken);
        var opened = await client.SendAsync(session);
        Assert.Equal(HttpStatusCode.NoContent, opened.StatusCode);
        var cookie = opened.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(MediaTokens.CookieName));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/media", cookie, StringComparison.OrdinalIgnoreCase);

        using var read = new HttpRequestMessage(HttpMethod.Get, first.AvatarUrl);
        read.Headers.Add("Cookie", cookie.Split(';')[0]);
        var image = await client.SendAsync(read);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/webp", image.Content.Headers.ContentType!.MediaType);
        Assert.Contains("immutable", image.Headers.CacheControl!.ToString());
        using (var decoded = SKBitmap.Decode(await image.Content.ReadAsByteArrayAsync()))
        {
            Assert.Equal(400, decoded.Width);
            Assert.Equal(400, decoded.Height); // recadrée en carré
        }

        var second = await OkAsync<ProfileView>(await UploadAsync("/api/me/profile/avatar", a.AccessToken, Png()));
        Assert.NotEqual(first.AvatarUrl, second.AvatarUrl);
        Assert.DoesNotContain(factory.Storage.Objects.Keys, k => k == "network" + first.AvatarUrl![6..]);

        // Signalement de la photo, retrait par l'administration (tracé).
        var reader = await StudentAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await ReportAsync(reader, "Photo", a.User.Id)).StatusCode);
        Assert.Contains(await GetAsync<List<NetworkReportedItem>>("/api/moderation/network", _admin), q => q.TargetType == NetworkReportTarget.Photo && q.TargetId == a.User.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/moderation/network/Photo/{a.User.Id}/remove", _admin, new ModerationDecision("Photo inappropriée"))).StatusCode);
        Assert.Null((await MeAsync(a)).AvatarUrl);
    }
}
