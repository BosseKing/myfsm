using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Identity.Infrastructure.Persistence;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;
using FsmHub.Modules.Notifications.Infrastructure;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Moderation;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CommunityPostRequest = FsmHub.Modules.Communities.Application.PostRequest;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Notifications : bons destinataires pour chaque événement, regroupement, blocage, contenu devenu inaccessible,
/// groupe secret (push neutre), heures calmes (annonce importante reportée), plafond de push, abonnements expirés,
/// fan-out par lots, idempotence après interruption, temps réel fermé à la révocation, panne du service push.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class NotificationsTests(FsmHubApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _admin = string.Empty;

    public async ValueTask InitializeAsync() => _admin = (await _api.LoginAdminAsync()).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Aides ----------

    private async Task<TestSession> StudentAsync(string className = "LEEA1TD1TP1")
    {
        var email = ApiDriver.UniqueEmail();
        var register = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
            new FsmHub.Modules.Identity.Application.RegisterRequest("Nour", "Notif" + Guid.NewGuid().ToString("N")[..8], email, "MotDePasse-123", "MotDePasse-123", factory.GroupIds[className]));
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

    private async Task<List<NotificationDto>> ListAsync(TestSession s) =>
        [.. (await OkAsync<NotificationPage>(await Send(HttpMethod.Get, "/api/notifications", s.AccessToken))).Items];

    /// <summary>Attend (traitement en arrière-plan) qu'une notification de ce type apparaisse.</summary>
    private async Task<NotificationDto> WaitForAsync(TestSession s, NotificationKind kind, Func<NotificationDto, bool>? where = null)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var found = (await ListAsync(s)).FirstOrDefault(n => n.Kind == kind && (where is null || where(n)));
            if (found is not null)
            {
                return found;
            }

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"Notification {kind} attendue pour {s.Email}.");
            await Task.Delay(150);
        }
    }

    /// <summary>Laisse le temps à la file d'être traitée, puis vérifie l'absence.</summary>
    private async Task AssertNoneAsync(TestSession s, NotificationKind kind)
    {
        await DrainAsync();
        Assert.DoesNotContain(await ListAsync(s), n => n.Kind == kind);
    }

    private async Task DrainAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var watch = Stopwatch.StartNew();
        while (await db.Jobs.AnyAsync(j => (j.Status == JobStatus.EnAttente || j.Status == JobStatus.EnCours) && j.NotBefore <= DateTimeOffset.UtcNow && j.ScheduleKey == null))
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60), "File des notifications non vidée.");
            await Task.Delay(150);
        }
    }

    private async Task<string> SubscribeAsync(TestSession s, bool quiet = false, Dictionary<NotificationCategory, DeliveryMode>? modes = null, string? quietStart = null, string? quietEnd = null)
    {
        var endpoint = $"https://push.example.test/{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, "/api/push/subscriptions", s.AccessToken, new SubscriptionRequest(endpoint, "p256dh", "auth", "Test"))).StatusCode);
        await OkAsync<SettingsDto>(await Send(HttpMethod.Put, "/api/notifications/settings", s.AccessToken,
            new SettingsRequest(modes ?? new Dictionary<NotificationCategory, DeliveryMode>(), quiet, quietStart ?? "22:00", quietEnd ?? "07:00")));
        return endpoint;
    }

    private async Task ConnectAsync(TestSession a, TestSession b)
    {
        var sent = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null)));
        await Send(HttpMethod.Post, $"/api/connections/requests/{sent.RequestId}/accept", b.AccessToken);
    }

    private async Task<NetworkPost> NetworkPostAsync(TestSession s, string body = "Bonjour la FSM") =>
        await OkAsync<NetworkPost>(await Send(HttpMethod.Post, "/api/network/posts", s.AccessToken, new NetworkPostRequest(body, NetworkVisibility.Fsm, null, null)));

    private async Task<CommunityDetail> ClubAsync(TestSession owner)
    {
        var club = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", owner.AccessToken,
            new CommunityRequest("Club " + Guid.NewGuid().ToString("N")[..6], "Club de test.", null, ClubCategory.Culture, "club@example.com", null)));
        return await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{club.Community.Id}/approve", _admin));
    }

    private async Task<CommunityDetail> GroupAsync(TestSession owner, GroupVisibility visibility) =>
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/groups", owner.AccessToken,
            new CommunityRequest("Groupe " + Guid.NewGuid().ToString("N")[..6], "Groupe de test.", null, null, null, visibility)));

    private async Task JoinGroupAsync(Guid groupId, TestSession owner, TestSession member)
    {
        await OkAsync<List<InviteResult>>(await Send(HttpMethod.Post, $"/api/communities/{groupId}/invitations", owner.AccessToken, new InviteRequest([member.User.Id])));
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/communities/{groupId}/invitation/accept", member.AccessToken));
    }

    private async Task<PostDto> CommunityPostAsync(Guid communityId, TestSession author, string body = "Nouvelle publication", PostKind kind = PostKind.Texte, DateTimeOffset? startsAt = null) =>
        await OkAsync<PostDto>(await Send(HttpMethod.Post, $"/api/communities/{communityId}/posts", author.AccessToken,
            new CommunityPostRequest(body, null, null, null, kind, startsAt, kind == PostKind.Evenement ? "Amphi A" : null)));

    // ---------- Réseau ----------

    [Fact]
    public async Task Connection_requests_and_acceptances_reach_the_right_person_with_push()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var endpoint = await SubscribeAsync(a);

        var sent = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, "Salut")));
        var n = await WaitForAsync(a, NotificationKind.ConnectionRequest);
        Assert.EndsWith("veut se connecter avec toi", n.Text);
        Assert.Equal(b.User.Id, n.Actor!.UserId);
        Assert.Contains(factory.Push.To(endpoint), m => m.Body.EndsWith("veut se connecter avec toi"));
        Assert.DoesNotContain(await ListAsync(b), x => x.Kind == NotificationKind.ConnectionRequest); // jamais pour sa propre action

        await Send(HttpMethod.Post, $"/api/connections/requests/{sent.RequestId}/accept", a.AccessToken);
        Assert.EndsWith("a accepté ta demande de connexion", (await WaitForAsync(b, NotificationKind.ConnectionAccepted)).Text);
    }

    [Fact]
    public async Task Removing_then_giving_back_a_like_never_counts_twice()
    {
        var author = await StudentAsync();
        var post = await NetworkPostAsync(author);
        var likers = new List<TestSession>();
        for (var i = 0; i < 5; i++)
        {
            likers.Add(await StudentAsync());
            await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", likers[^1].AccessToken);
        }

        await WaitForAsync(author, NotificationKind.PostLiked, n => n.ActorCount == 5 && n.Actor!.UserId == likers[4].User.Id);

        // Le premier (absent des 3 derniers auteurs gardés) puis le dernier retirent et remettent leur J'aime.
        foreach (var who in new[] { likers[0], likers[4] })
        {
            await Send(HttpMethod.Delete, $"/api/network/posts/{post.Id}/like", who.AccessToken);
            await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", who.AccessToken);
        }

        await DrainAsync();
        var n = await WaitForAsync(author, NotificationKind.PostLiked, x => x.Actor!.UserId == likers[4].User.Id);
        Assert.Equal(5, n.ActorCount);
        Assert.EndsWith("et 4 autres ont aimé ta publication", n.Text);
        Assert.Single(await ListAsync(author), x => x.Kind == NotificationKind.PostLiked);

        // L'auteur aime sa propre publication : le compteur (J'aime des autres) ne bouge pas.
        await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", author.AccessToken);
        await Send(HttpMethod.Delete, $"/api/network/posts/{post.Id}/like", likers[1].AccessToken);
        await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", likers[1].AccessToken);
        await DrainAsync();
        n = await WaitForAsync(author, NotificationKind.PostLiked, x => x.Actor!.UserId == likers[1].User.Id);
        Assert.Equal(5, n.ActorCount);
    }

    [Fact]
    public async Task Five_likes_make_one_grouped_notification_and_own_likes_notify_nobody()
    {
        var author = await StudentAsync();
        var post = await NetworkPostAsync(author);
        await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", author.AccessToken);
        for (var i = 0; i < 5; i++)
        {
            var liker = await StudentAsync();
            await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", liker.AccessToken);
        }

        await WaitForAsync(author, NotificationKind.PostLiked, n => n.ActorCount == 5);
        var likes = (await ListAsync(author)).Where(n => n.Kind == NotificationKind.PostLiked).ToList();
        Assert.Single(likes);
        Assert.EndsWith("et 4 autres ont aimé ta publication", likes[0].Text);
        Assert.False(likes[0].Read);

        // Clic : lue, et le lien de la publication.
        var opened = await OkAsync<OpenResult>(await Send(HttpMethod.Post, $"/api/notifications/{likes[0].Id}/open", author.AccessToken));
        Assert.Equal($"/reseau/publications/{post.Id}", opened.Url);
        Assert.Equal(0, (await OkAsync<UnreadCount>(await Send(HttpMethod.Get, "/api/notifications/unread-count", author.AccessToken))).Count);
    }

    [Fact]
    public async Task Comments_and_replies_notify_the_post_author_and_the_comment_author()
    {
        var author = await StudentAsync();
        var commenter = await StudentAsync();
        var post = await NetworkPostAsync(author);
        var thread = await OkAsync<FsmHub.Modules.Interactions.Application.InteractionThread>(await Send(HttpMethod.Post, "/api/interactions/comments", commenter.AccessToken,
            new FsmHub.Modules.Interactions.Application.NewCommentRequest(new("Network", "Publication", post.Id), "Super", null)));
        var comment = thread.Comments.Single();
        Assert.EndsWith("a commenté ta publication", (await WaitForAsync(author, NotificationKind.PostCommented)).Text);

        await Send(HttpMethod.Post, "/api/interactions/comments", author.AccessToken,
            new FsmHub.Modules.Interactions.Application.NewCommentRequest(new("Network", "Publication", post.Id), "Merci", comment.Id));
        Assert.EndsWith("a répondu à ton commentaire", (await WaitForAsync(commenter, NotificationKind.CommentReplied)).Text);
        await AssertNoneAsync(author, NotificationKind.CommentReplied);
    }

    /// <summary>
    /// Notification « commentaire » telle que l'ancien code du réseau l'enregistrait (avant le moteur d'interactions) :
    /// sa source est la publication, pas le commentaire ; elle reste ouvrable après la migration.
    /// </summary>
    [Fact]
    public async Task A_comment_notification_created_before_the_interactions_migration_stays_openable()
    {
        var author = await StudentAsync();
        var commenter = await StudentAsync();
        var post = await NetworkPostAsync(author);
        var id = Guid.CreateVersion7();
        var url = $"/reseau/publications/{post.Id}#commentaires";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.Notifications.Add(new Notification
            {
                Id = id, RecipientId = author.User.Id, Kind = NotificationKind.PostCommented,
                Category = NotificationRules.CategoryOf(NotificationKind.PostCommented, false), GroupKey = $"comment:{post.Id:N}",
                SourceModule = "Network", SourceType = "Post", SourceId = post.Id.ToString(), Url = url,
                ActorIds = [commenter.User.Id], ActorCount = 1, EventCount = 1, CreatedAt = now, UpdatedAt = now,
            });
            await db.SaveChangesAsync();
        }

        var listed = (await ListAsync(author)).Single(n => n.Id == id);
        Assert.False(listed.Unavailable);
        var opened = await OkAsync<OpenResult>(await Send(HttpMethod.Post, $"/api/notifications/{id}/open", author.AccessToken));
        Assert.False(opened.Unavailable);
        Assert.Equal(url, opened.Url);
    }

    [Fact]
    public async Task Blocked_accounts_never_notify_and_past_notifications_disappear()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        var post = await NetworkPostAsync(a);
        await Send(HttpMethod.Put, $"/api/network/posts/{post.Id}/like", b.AccessToken);
        await WaitForAsync(a, NotificationKind.PostLiked);

        await Send(HttpMethod.Put, $"/api/blocks/{b.User.Id}", a.AccessToken);
        Assert.DoesNotContain(await ListAsync(a), n => n.Kind == NotificationKind.PostLiked);

        // Une publication de club écrite par un compte bloqué ne notifie pas l'abonné qui l'a bloqué.
        var owner = await StudentAsync();
        var follower = await StudentAsync();
        var club = await ClubAsync(owner);
        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", a.AccessToken);
        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", follower.AccessToken);
        await Send(HttpMethod.Put, $"/api/blocks/{owner.User.Id}", a.AccessToken);
        await CommunityPostAsync(club.Community.Id, owner);
        await WaitForAsync(follower, NotificationKind.ClubPost);
        Assert.DoesNotContain(await ListAsync(a), n => n.Kind == NotificationKind.ClubPost);
    }

    [Fact]
    public async Task A_deleted_post_or_a_left_group_shows_unavailable_content()
    {
        var author = await StudentAsync();
        var commenter = await StudentAsync();
        var post = await NetworkPostAsync(author);
        await Send(HttpMethod.Post, "/api/interactions/comments", commenter.AccessToken,
            new FsmHub.Modules.Interactions.Application.NewCommentRequest(new("Network", "Publication", post.Id), "Hello", null));
        var n = await WaitForAsync(author, NotificationKind.PostCommented);
        await Send(HttpMethod.Delete, $"/api/network/posts/{post.Id}", author.AccessToken);
        var after = (await ListAsync(author)).Single(x => x.Id == n.Id);
        Assert.True(after.Unavailable);
        Assert.Equal("Contenu indisponible", after.Text);
        Assert.Null(after.Url);
        Assert.True((await OkAsync<OpenResult>(await Send(HttpMethod.Post, $"/api/notifications/{n.Id}/open", author.AccessToken))).Unavailable);

        var owner = await StudentAsync();
        var member = await StudentAsync();
        var group = await GroupAsync(owner, GroupVisibility.Visible);
        await JoinGroupAsync(group.Community.Id, owner, member);
        await CommunityPostAsync(group.Community.Id, owner, "Révision demain");
        var gp = await WaitForAsync(member, NotificationKind.GroupPost);
        Assert.False(gp.Unavailable);
        await Send(HttpMethod.Post, $"/api/communities/{group.Community.Id}/people/{member.User.Id}/remove", owner.AccessToken);
        Assert.True((await ListAsync(member)).Single(x => x.Id == gp.Id).Unavailable);
    }

    // ---------- Clubs et groupes ----------

    [Fact]
    public async Task Club_decisions_memberships_roles_and_posts_reach_the_right_people()
    {
        var owner = await StudentAsync();
        var refused = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", owner.AccessToken,
            new CommunityRequest("Club " + Guid.NewGuid().ToString("N")[..6], "Club.", null, ClubCategory.Culture, "club@example.com", null)));
        await Send(HttpMethod.Post, $"/api/admin/communities/{refused.Community.Id}/reject", _admin, new DecisionRequest("Nom trop proche d'un club existant"));
        Assert.EndsWith("est refusée : Nom trop proche d'un club existant", (await WaitForAsync(owner, NotificationKind.ClubRequestRefused)).Text);

        var club = await ClubAsync(owner);
        await WaitForAsync(owner, NotificationKind.ClubRequestApproved);

        var member = await StudentAsync();
        var follower = await StudentAsync();
        var outsider = await StudentAsync();
        await Send(HttpMethod.Post, $"/api/communities/{club.Community.Id}/membership", member.AccessToken, new MembershipRequest(null));
        await Send(HttpMethod.Post, $"/api/communities/{club.Community.Id}/people/{member.User.Id}/confirm", owner.AccessToken);
        Assert.Contains("est confirmée", (await WaitForAsync(member, NotificationKind.MembershipConfirmed)).Text);
        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/people/{member.User.Id}/role", owner.AccessToken, new RoleRequest(CommunityRole.Redacteur));
        Assert.Contains("rédacteur", (await WaitForAsync(member, NotificationKind.CommunityRoleChanged)).Text);

        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", follower.AccessToken);
        await CommunityPostAsync(club.Community.Id, owner, "Atelier jeudi");
        Assert.Contains("Atelier jeudi", (await WaitForAsync(follower, NotificationKind.ClubPost)).Text);
        await WaitForAsync(member, NotificationKind.ClubPost);
        await AssertNoneAsync(outsider, NotificationKind.ClubPost);
        await AssertNoneAsync(owner, NotificationKind.ClubPost);
    }

    [Fact]
    public async Task Event_reminders_are_scheduled_moved_cancelled_and_sent_to_interested_people()
    {
        var owner = await StudentAsync();
        var interested = await StudentAsync();
        var other = await StudentAsync();
        var club = await ClubAsync(owner);
        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", other.AccessToken);
        var start = DateTimeOffset.UtcNow.AddDays(2);
        var evt = await CommunityPostAsync(club.Community.Id, owner, "Tournoi d'échecs", PostKind.Evenement, start);
        await Send(HttpMethod.Put, $"/api/posts/{evt.Post.Id}/interest", interested.AccessToken);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var key = $"reminder:{evt.Post.Id:N}";
        var job = await db.Jobs.AsNoTracking().SingleAsync(j => j.ScheduleKey == key);
        Assert.Equal(start.AddHours(-1).ToUnixTimeSeconds(), job.NotBefore.ToUnixTimeSeconds());

        // Événement déplacé : rappel recalculé.
        var moved = start.AddDays(1);
        await OkAsync<PostDto>(await Send(HttpMethod.Put, $"/api/posts/{evt.Post.Id}", owner.AccessToken,
            new CommunityPostRequest("Tournoi d'échecs", null, null, null, PostKind.Evenement, moved, "Amphi B")));
        Assert.Equal(moved.AddHours(-1).ToUnixTimeSeconds(), (await db.Jobs.AsNoTracking().SingleAsync(j => j.ScheduleKey == key)).NotBefore.ToUnixTimeSeconds());

        // Heure du rappel : seuls les intéressés le reçoivent.
        await db.Jobs.Where(j => j.ScheduleKey == key).ExecuteUpdateAsync(s => s.SetProperty(j => j.NotBefore, DateTimeOffset.UtcNow.AddSeconds(-1)));
        factory.Services.GetRequiredService<JobSignal>().Notify();
        Assert.Contains("commence dans 1 heure", (await WaitForAsync(interested, NotificationKind.EventReminder)).Text);
        await AssertNoneAsync(other, NotificationKind.EventReminder);

        // Événement supprimé : rappel annulé.
        var evt2 = await CommunityPostAsync(club.Community.Id, owner, "Conférence", PostKind.Evenement, start);
        Assert.True(await db.Jobs.AnyAsync(j => j.ScheduleKey == $"reminder:{evt2.Post.Id:N}"));
        await Send(HttpMethod.Delete, $"/api/posts/{evt2.Post.Id}", owner.AccessToken);
        Assert.False(await db.Jobs.AnyAsync(j => j.ScheduleKey == $"reminder:{evt2.Post.Id:N}" && j.Status == JobStatus.EnAttente));
    }

    [Fact]
    public async Task Group_invitations_join_requests_acceptances_and_posts()
    {
        var owner = await StudentAsync();
        var invited = await StudentAsync();
        var applicant = await StudentAsync();
        var group = await GroupAsync(owner, GroupVisibility.Visible);

        await Send(HttpMethod.Post, $"/api/communities/{group.Community.Id}/invitations", owner.AccessToken, new InviteRequest([invited.User.Id]));
        Assert.Contains("t'invite à rejoindre le groupe", (await WaitForAsync(invited, NotificationKind.GroupInvitation)).Text);

        await Send(HttpMethod.Post, $"/api/communities/{group.Community.Id}/join", applicant.AccessToken);
        Assert.Contains("demande à rejoindre", (await WaitForAsync(owner, NotificationKind.GroupJoinRequest)).Text);
        await Send(HttpMethod.Post, $"/api/communities/{group.Community.Id}/people/{applicant.User.Id}/confirm", owner.AccessToken);
        await WaitForAsync(applicant, NotificationKind.GroupRequestAccepted);

        await CommunityPostAsync(group.Community.Id, owner, "Rendez-vous à la BU");
        await WaitForAsync(applicant, NotificationKind.GroupPost);
        await AssertNoneAsync(invited, NotificationKind.GroupPost); // invité, pas encore membre
    }

    [Fact]
    public async Task Secret_group_pushes_are_neutral_on_the_lock_screen()
    {
        var owner = await StudentAsync();
        var member = await StudentAsync();
        var group = await GroupAsync(owner, GroupVisibility.Secret);
        await JoinGroupAsync(group.Community.Id, owner, member);
        var endpoint = await SubscribeAsync(member, modes: new() { [NotificationCategory.ClubsGroupes] = DeliveryMode.Push });

        await CommunityPostAsync(group.Community.Id, owner, "Sujet confidentiel du projet");
        var inApp = await WaitForAsync(member, NotificationKind.GroupPost);
        Assert.Contains(group.Community.Name, inApp.Text); // dans l'appli (membre) : nom du groupe

        var watch = Stopwatch.StartNew();
        while (factory.Push.To(endpoint).Count == 0 && watch.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(100);
        var push = Assert.Single(factory.Push.To(endpoint));
        Assert.Equal("Nouvelle publication dans un de tes groupes", push.Body);
        Assert.DoesNotContain(group.Community.Name, push.Body + push.Title);
        Assert.DoesNotContain("confidentiel", push.Body);
    }

    // ---------- Annonces ----------

    [Fact]
    public async Task Announcements_reach_their_classes_only_and_comments_notify_the_author()
    {
        var target = await StudentAsync("LEEA1TD1TP1");
        var other = await StudentAsync("MPI1TD1TP1");
        var ann = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest("Examen de physique", "Salle 101.", AnnouncementCategory.Examen,
                [new TargetRequest(TargetKind.Classe, null, null, null, null, factory.GroupIds["LEEA1TD1TP1"])], null, false, null, null)));
        Assert.Equal("Nouvelle annonce : Examen de physique", (await WaitForAsync(target, NotificationKind.Announcement, n => n.Url!.Contains(ann.Announcement.Id.ToString()))).Text);
        await DrainAsync();
        Assert.DoesNotContain(await ListAsync(other), n => n.Kind == NotificationKind.Announcement && n.Url == $"/annonces/{ann.Announcement.Id}");

        var delegateAnn = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest("Réunion", "Mardi.", AnnouncementCategory.Information, [new TargetRequest(TargetKind.Fac, null, null, null, null, null)], null, false, null, null)));
        await Send(HttpMethod.Post, "/api/interactions/comments", target.AccessToken, new FsmHub.Modules.Interactions.Application.NewCommentRequest(
            new FsmHub.Modules.Interactions.Contracts.ContentRef("Announcements", "Annonce", delegateAnn.Announcement.Id), "Quelle salle ?", null));
        var adminSession = await _api.LoginAdminAsync();
        Assert.Contains("a commenté ton annonce « Réunion »", (await WaitForAsync(adminSession, NotificationKind.AnnouncementCommented)).Text);
    }

    [Fact]
    public async Task An_important_announcement_during_quiet_hours_is_pushed_at_their_end_if_still_visible()
    {
        var student = await StudentAsync("LEEA1TD2TP3");
        // Heures calmes couvrant maintenant (heure de Tunis).
        var now = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, NotificationRules.Tunis);
        var endpoint = await SubscribeAsync(student, quiet: true, quietStart: now.AddHours(-1).ToString("HH:mm"), quietEnd: now.AddHours(1).ToString("HH:mm"));
        var targets = new[] { new TargetRequest(TargetKind.Classe, null, null, null, null, factory.GroupIds["LEEA1TD2TP3"]) };
        var pin = DateTimeOffset.UtcNow.AddDays(2);
        var kept = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest("Cours annulé demain", "Important.", AnnouncementCategory.Information, targets, null, true, pin, null)));
        var removed = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest("Erreur de salle", "Important.", AnnouncementCategory.Information, targets, null, true, pin, null)));
        await WaitForAsync(student, NotificationKind.Announcement, n => n.Url == $"/annonces/{kept.Announcement.Id}");
        await WaitForAsync(student, NotificationKind.Announcement, n => n.Url == $"/annonces/{removed.Announcement.Id}");
        Assert.Empty(factory.Push.To(endpoint)); // rien pendant les heures calmes

        // Une annonce retirée avant la fin des heures calmes n'est pas envoyée.
        Assert.True((await Send(HttpMethod.Post, $"/api/announcements/{removed.Announcement.Id}/moderation/remove", _admin,
            new ContentModerationRequest(ReportReason.HorsSujet, "Doublon"))).IsSuccessStatusCode);

        // Fin des heures calmes.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
            Assert.Equal(2, await db.DeferredPushes.CountAsync(d => d.RecipientId == student.User.Id));
            await db.DeferredPushes.Where(d => d.RecipientId == student.User.Id).ExecuteUpdateAsync(s => s.SetProperty(d => d.DueAt, DateTimeOffset.UtcNow.AddMinutes(-1)));
            await db.Settings.Where(s => s.UserId == student.User.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.QuietEnabled, false));
        }

        await factory.Services.GetRequiredService<NotificationWorker>().DeferredPushesAsync(CancellationToken.None);
        var pushed = Assert.Single(factory.Push.To(endpoint));
        Assert.Contains("Cours annulé demain", pushed.Body);
    }

    // ---------- Push ----------

    [Fact]
    public async Task Over_10_pushes_an_hour_the_rest_stays_in_the_bell_and_expired_subscriptions_are_removed()
    {
        var a = await StudentAsync();
        var endpoint = await SubscribeAsync(a);
        var quota = factory.Services.GetRequiredService<IHourlyQuota>();
        for (var i = 0; i < NotificationRules.PushPerHour; i++)
        {
            await quota.TryAcquireAsync("push", a.User.Id, NotificationRules.PushPerHour);
        }

        var b = await StudentAsync();
        await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null));
        await WaitForAsync(a, NotificationKind.ConnectionRequest);
        await DrainAsync();
        Assert.Empty(factory.Push.To(endpoint));

        // Abonnement expiré (410) : supprimé automatiquement.
        var c = await StudentAsync();
        var gone = await SubscribeAsync(c);
        factory.Push.Gone[gone] = true;
        var d = await StudentAsync();
        await Send(HttpMethod.Post, "/api/connections/requests", d.AccessToken, new SendRequest(c.User.Id, null));
        await WaitForAsync(c, NotificationKind.ConnectionRequest);
        await DrainAsync();
        Assert.Empty(await OkAsync<List<DeviceDto>>(await Send(HttpMethod.Get, "/api/push/subscriptions", c.AccessToken)));
    }

    [Fact]
    public async Task A_broken_push_service_never_breaks_the_original_action()
    {
        var a = await StudentAsync();
        await SubscribeAsync(a);
        var b = await StudentAsync();
        factory.Push.Broken = true;
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null))).StatusCode);
            await WaitForAsync(a, NotificationKind.ConnectionRequest);
        }
        finally
        {
            factory.Push.Broken = false;
        }
    }

    // ---------- Modération et compte ----------

    [Fact]
    public async Task Moderation_and_account_events()
    {
        var author = await StudentAsync();
        var post = await NetworkPostAsync(author, "Contenu douteux");
        for (var i = 0; i < ModerationRules.ReportsToHide; i++)
        {
            var reporter = await StudentAsync();
            await Send(HttpMethod.Post, "/api/interactions/reports", reporter.AccessToken,
                new FsmHub.Modules.Interactions.Application.InteractionContentReport(new("Network", "Publication", post.Id), ReportReason.Inapproprie, null));
        }

        Assert.Contains("masqué après plusieurs signalements", (await WaitForAsync(author, NotificationKind.ContentHidden)).Text);
        var admin = await _api.LoginAdminAsync();
        var queue = await WaitForAsync(admin, NotificationKind.ModerationQueue, n => n.Text.Contains("réseau"));
        Assert.Matches(@"^\d+ nouveaux éléments à modérer|^Un nouvel élément", queue.Text);
        Assert.Single(await ListAsync(admin), n => n.Kind == NotificationKind.ModerationQueue && n.Text.Contains("réseau"));

        await Send(HttpMethod.Post, $"/api/moderation/network/Publication/{post.Id}/remove", _admin, new ModerationDecision("Propos injurieux"));
        Assert.EndsWith("retiré par la modération : Propos injurieux", (await WaitForAsync(author, NotificationKind.ContentRemoved)).Text);
        await Send(HttpMethod.Post, $"/api/admin/users/{author.User.Id}/posting-suspension", _admin, new PostingSuspensionRequest(DateTimeOffset.UtcNow.AddDays(7), "Spam"));
        Assert.Contains("Spam", (await WaitForAsync(author, NotificationKind.PostingSuspended)).Text);

        // Compte vérifié par l'administration, changement de rôle.
        var fresh = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        await Send(HttpMethod.Post, $"/api/admin/users/{fresh.User.Id}/verify", _admin);
        Assert.StartsWith("Ton compte a été vérifié par", (await WaitForAsync(fresh, NotificationKind.AccountVerified)).Text);
        await Send(HttpMethod.Put, $"/api/admin/users/{fresh.User.Id}/role", _admin, new FsmHub.Modules.Identity.Application.ChangeRoleRequest(FsmHub.Modules.Identity.Domain.UserRole.Delegue));
        Assert.Equal("Tu es maintenant délégué de ta classe", (await WaitForAsync(fresh, NotificationKind.RoleChanged)).Text);
    }

    [Fact]
    public async Task Disabled_categories_and_muted_clubs_receive_nothing_but_account_cannot_be_disabled()
    {
        var owner = await StudentAsync();
        var muted = await StudentAsync();
        var off = await StudentAsync();
        var club = await ClubAsync(owner);
        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", muted.AccessToken);
        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", off.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, $"/api/notifications/mutes/club:{club.Community.Id}", muted.AccessToken, new MuteRequest("Club"))).StatusCode);
        var saved = await OkAsync<SettingsDto>(await Send(HttpMethod.Put, "/api/notifications/settings", off.AccessToken,
            new SettingsRequest(new Dictionary<NotificationCategory, DeliveryMode> { [NotificationCategory.ClubsGroupes] = DeliveryMode.Desactive, [NotificationCategory.Compte] = DeliveryMode.Desactive }, true, "22:00", "07:00")));
        Assert.Equal(DeliveryMode.Appli, saved.Categories.Single(c => c.Category == NotificationCategory.Compte).Mode);

        await CommunityPostAsync(club.Community.Id, owner);
        await AssertNoneAsync(muted, NotificationKind.ClubPost);
        Assert.DoesNotContain(await ListAsync(off), n => n.Kind == NotificationKind.ClubPost);
    }

    // ---------- Fan-out, idempotence, conservation ----------

    [Fact]
    public async Task An_announcement_to_the_whole_faculty_is_fanned_out_in_batches_without_slowing_down_publication()
    {
        var viewer = await StudentAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await identity.Database.ExecuteSqlAsync($"""
                INSERT INTO identity.users
                SELECT (jsonb_populate_record(NULL::identity.users, to_jsonb(u) || jsonb_build_object(
                    'id', gen_random_uuid(), 'first_name', 'Fan' || g, 'last_name', 'Out' || g,
                    'email', 'fanout' || g || '-' || gen_random_uuid() || '@example.com', 'university_email', NULL))).*
                FROM identity.users u, generate_series(1, 5000) g
                WHERE u.id = {viewer.User.Id}
                """);
        }

        var watch = Stopwatch.StartNew();
        var ann = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest("Fermeture exceptionnelle", "La fac ferme samedi.", AnnouncementCategory.Information,
                [new TargetRequest(TargetKind.Fac, null, null, null, null, null)], null, false, null, null)));
        Assert.True(watch.ElapsedMilliseconds < 2000, $"Publication : {watch.ElapsedMilliseconds} ms");

        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var identityDb = check.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var expected = await identityDb.Users.CountAsync(u => u.Status == FsmHub.Modules.Identity.Domain.UserStatus.Active && u.VerifiedAt != null
            && u.Role != FsmHub.Modules.Identity.Domain.UserRole.Admin);
        var key = $"ann:{ann.Announcement.Id:N}";
        var fan = Stopwatch.StartNew();
        while (await db.Notifications.CountAsync(n => n.GroupKey == key) < expected)
        {
            Assert.True(fan.Elapsed < TimeSpan.FromSeconds(120), $"{await db.Notifications.CountAsync(n => n.GroupKey == key)} / {expected} notifiés");
            await Task.Delay(250);
        }

        Assert.Equal(expected, await db.Notifications.CountAsync(n => n.GroupKey == key));
        await WaitForAsync(viewer, NotificationKind.Announcement, n => n.Url == $"/annonces/{ann.Announcement.Id}");
    }

    [Fact]
    public async Task A_job_interrupted_in_the_middle_never_creates_or_pushes_twice()
    {
        var recipients = Enumerable.Range(0, 1200).Select(_ => Guid.NewGuid()).ToList();
        var subscribed = recipients.Take(5).ToList();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        foreach (var user in subscribed)
        {
            db.Subscriptions.Add(new FsmHub.Modules.Notifications.Domain.PushSubscription
            {
                Id = Guid.NewGuid(), UserId = user, Endpoint = $"https://push.example.test/{user:N}", P256dh = "k", Auth = "a", CreatedAt = DateTimeOffset.UtcNow,
            });
            db.Settings.Add(new NotificationSettings { UserId = user, QuietEnabled = false, UpdatedAt = DateTimeOffset.UtcNow });
        }

        var key = $"test:{Guid.NewGuid():N}";
        var job = new NotificationJob
        {
            Id = Guid.CreateVersion7(),
            EventJson = System.Text.Json.JsonSerializer.Serialize(
                new NotificationEvent(NotificationKind.ConnectionRequest, Audience.Users(recipients), null, null, "/reseau", key),
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } }),
            // Réservé à ce test (le traitement en arrière-plan ne le prend pas).
            Status = JobStatus.EnCours, LockedUntil = DateTimeOffset.UtcNow.AddHours(1), NotBefore = DateTimeOffset.UtcNow.AddYears(1),
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.Jobs.Add(job);
        await db.SaveChangesAsync();
        var worker = factory.Services.GetRequiredService<NotificationWorker>();

        // Premier lot traité, puis « plantage » : l'avancement est perdu, le traitement reprend du début.
        await worker.ProcessAsync(scope.ServiceProvider, db, job, maxBatches: 1, CancellationToken.None);
        Assert.Equal(500, await db.Notifications.CountAsync(n => n.GroupKey == key));
        var pushedBefore = subscribed.Sum(u => factory.Push.To($"https://push.example.test/{u:N}").Count);
        job.Cursor = null;
        await db.SaveChangesAsync();
        await worker.ProcessAsync(scope.ServiceProvider, db, job, maxBatches: int.MaxValue, CancellationToken.None);

        Assert.Equal(JobStatus.Termine, job.Status);
        Assert.Equal(recipients.Count, await db.Notifications.CountAsync(n => n.GroupKey == key));
        Assert.Equal(recipients.Count, await db.Notifications.Where(n => n.GroupKey == key).Select(n => n.RecipientId).Distinct().CountAsync());
        Assert.True(await db.Notifications.Where(n => n.GroupKey == key).AllAsync(n => n.EventCount == 1));
        foreach (var user in subscribed)
        {
            Assert.Single(factory.Push.To($"https://push.example.test/{user:N}")); // jamais deux fois
        }

        Assert.True(pushedBefore <= subscribed.Count);
    }

    [Fact]
    public async Task Notifications_are_kept_90_days()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null));
        var n = await WaitForAsync(a, NotificationKind.ConnectionRequest);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        await db.Notifications.Where(x => x.Id == n.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.UpdatedAt, DateTimeOffset.UtcNow.AddDays(-91)));
        Assert.DoesNotContain(await ListAsync(a), x => x.Id == n.Id);
    }

    // ---------- Temps réel ----------

    private HubConnection Hub(TestSession s) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/notifications"), o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                o.AccessTokenProvider = () => Task.FromResult<string?>(s.AccessToken);
            })
            .Build();

    [Fact]
    public async Task Realtime_signals_new_notifications_and_closes_on_logout_everywhere_suspension_and_unverification()
    {
        var a = await StudentAsync();
        var b = await StudentAsync();
        await using var connection = Hub(a);
        var changed = new TaskCompletionSource();
        connection.On("changed", () => changed.TrySetResult());
        await connection.StartAsync();
        await Send(HttpMethod.Post, "/api/connections/requests", b.AccessToken, new SendRequest(a.User.Id, null));
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(20));

        await AssertClosedAsync(connection, () => Send(HttpMethod.Post, "/api/auth/logout-all", a.AccessToken));

        var c = await StudentAsync();
        await using var suspended = Hub(c);
        await suspended.StartAsync();
        await AssertClosedAsync(suspended, () => Send(HttpMethod.Post, $"/api/admin/users/{c.User.Id}/suspend", _admin));

        var d = await StudentAsync();
        await using var unverified = Hub(d);
        await unverified.StartAsync();
        await AssertClosedAsync(unverified, () => Send(HttpMethod.Post, $"/api/admin/users/{d.User.Id}/unverify", _admin));
    }

    private static async Task AssertClosedAsync(HubConnection connection, Func<Task<HttpResponseMessage>> action)
    {
        var closed = new TaskCompletionSource();
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        Assert.Equal(HubConnectionState.Connected, connection.State);
        var response = await action();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}");
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal(HubConnectionState.Disconnected, connection.State);
    }
}
