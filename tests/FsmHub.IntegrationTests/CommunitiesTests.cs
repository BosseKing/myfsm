using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Communities.Domain;
using FsmHub.Modules.Communities.Infrastructure;
using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Interactions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SkiaSharp;

namespace FsmHub.IntegrationTests;

/// <summary>Clubs, groupes, publications, vidéos et cas limites (passation, suspension, 404, idempotence, droits en base).</summary>
[Collection(ApiCollection.Name)]
public sealed class CommunitiesTests(FsmHubApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _admin = string.Empty;

    public async ValueTask InitializeAsync() => _admin = (await _api.LoginAdminAsync()).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Aides ----------

    private async Task<TestSession> UserAsync(string className = "LEEA1TD1TP1", string? lastName = null)
    {
        TestSession session;
        if (lastName is null)
        {
            session = await _api.RegisterAsync(factory.GroupIds[className]);
        }
        else
        {
            var email = $"{Guid.NewGuid():N}@example.com";
            var register = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
                new FsmHub.Modules.Identity.Application.RegisterRequest("Nour", lastName, email, "MotDePasse-123", "MotDePasse-123", factory.GroupIds[className]));
            Assert.Equal(HttpStatusCode.Created, register.StatusCode);
            session = await _api.LoginAsync(email, "MotDePasse-123");
        }

        await _api.VerifyWithUniversityEmailAsync(session);
        return session;
    }

    private static string Unique(string name) => $"{name} {Guid.NewGuid().ToString("N")[..6]}";

    private static CommunityRequest Club(string name) => new(name, "Le club de la fac.", null, ClubCategory.Culture, "club@example.com", null);

    private static CommunityRequest Group(string name, GroupVisibility visibility = GroupVisibility.Visible) =>
        new(name, "Groupe de révision.", null, null, null, visibility);

    private async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) => _api.SendAsync(method, url, body, token);

    private async Task<T> GetAsync<T>(string url, string token) => await OkAsync<T>(await Send(HttpMethod.Get, url, token));

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString();

    private async Task<CommunityDetail> ApprovedClubAsync(TestSession owner, string? name = null)
    {
        var club = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", owner.AccessToken, Club(name ?? Unique("Club"))));
        return await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{club.Community.Id}/approve", _admin));
    }

    private async Task<CommunityDetail> GroupAsync(TestSession owner, GroupVisibility visibility = GroupVisibility.Visible) =>
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/groups", owner.AccessToken, Group(Unique("Révisions"), visibility)));

    /// <summary>Invite puis fait accepter : membre confirmé.</summary>
    private async Task AddMemberAsync(Guid groupId, TestSession owner, TestSession member)
    {
        await OkAsync<List<InviteResult>>(await Send(HttpMethod.Post, $"/api/communities/{groupId}/invitations", owner.AccessToken, new InviteRequest([member.User.Id])));
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/communities/{groupId}/invitation/accept", member.AccessToken));
    }

    private async Task<HttpResponseMessage> UploadAsync(string url, string token, Guid? communityId, byte[] content, string name)
    {
        using var form = new MultipartFormDataContent();
        if (communityId is { } id) form.Add(new StringContent(id.ToString()), "communityId");
        var part = new ByteArrayContent(content);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(part, "file", name);
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await factory.CreateClient().SendAsync(request);
    }

    private static byte[] Photo()
    {
        using var bitmap = new SKBitmap(200, 200);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.Teal);
        return SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    private async Task<PostDto> PostAsync(Guid communityId, string token, PostRequest request) =>
        await OkAsync<PostDto>(await Send(HttpMethod.Post, $"/api/communities/{communityId}/posts", token, request));

    private static PostRequest Text(string body) => new(body, null, null, null);

    // Commentaires et signalements : moteur d'interactions (contenu « Communities / Post »).
    private static ContentRef PostRef(Guid id) => new("Communities", "Post", id);

    private Task<HttpResponseMessage> CommentAsync(TestSession s, Guid postId, string body, Guid? parentId = null) =>
        Send(HttpMethod.Post, "/api/interactions/comments", s.AccessToken, new NewCommentRequest(PostRef(postId), body, parentId));

    private async Task<InteractionComment> CommentOkAsync(TestSession s, Guid postId, string body, Guid? parentId = null) =>
        (await OkAsync<InteractionThread>(await CommentAsync(s, postId, body, parentId))).Comments.Where(c => c.IsMine && c.Body == body).OrderBy(c => c.CreatedAt).Last();

    private async Task<InteractionThread?> ThreadAsync(string token, Guid postId) =>
        (await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", token, new ThreadsRequest([PostRef(postId)])))).SingleOrDefault();

    private Task<HttpResponseMessage> ReportPostAsync(TestSession s, Guid postId) =>
        Send(HttpMethod.Post, "/api/interactions/reports", s.AccessToken, new InteractionContentReport(PostRef(postId), ReportReason.Inapproprie, "Insultes"));

    private Task<HttpResponseMessage> ReportCommentAsync(TestSession s, Guid commentId) =>
        Send(HttpMethod.Post, $"/api/interactions/comments/{commentId}/reports", s.AccessToken, new InteractionReportRequest(ReportReason.Inapproprie, null));

    [Fact]
    public async Task Post_comment_replies_attach_to_the_original_comment_on_one_level_only()
    {
        var owner = await UserAsync();
        var member = await UserAsync("LEEA1TD1TP2");
        var group = await GroupAsync(owner);
        await AddMemberAsync(group.Community.Id, owner, member);
        var post = await PostAsync(group.Community.Id, owner.AccessToken, Text("Qui vient samedi ?"));
        var other = await PostAsync(group.Community.Id, owner.AccessToken, Text("Autre sujet"));
        var first = await CommentOkAsync(member, post.Post.Id, "Moi !");
        var reply = await CommentOkAsync(owner, post.Post.Id, "Super", first.Id);
        var nested = await CommentOkAsync(member, post.Post.Id, "À samedi", reply.Id);
        Assert.Null(first.ParentId);
        Assert.Equal(first.Id, reply.ParentId);
        Assert.Equal(first.Id, nested.ParentId);
        Assert.Equal(3, (await GetAsync<PostDto>($"/api/posts/{post.Post.Id}", owner.AccessToken)).Post.CommentCount);

        Assert.Equal(HttpStatusCode.NotFound, (await CommentAsync(member, other.Post.Id, "Ailleurs", first.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CommentAsync(member, post.Post.Id, "Perdu", Guid.NewGuid())).StatusCode);
    }

    /// <summary>
    /// Commentaires de groupe par le moteur : étudiants « Prénom N. », l'auteur de la publication supprime, les
    /// administrateurs du groupe modèrent (file filtrée sur leur groupe) ; l'administration ne voit un commentaire
    /// signalé qu'une fois transmis, puis peut le retirer (motif montré à son auteur).
    /// </summary>
    [Fact]
    public async Task Group_comments_are_moderated_by_the_group_then_by_the_admin_once_escalated()
    {
        var owner = await UserAsync();
        var author = await UserAsync("LEEA1TD1TP2", lastName: "Zeroual");
        var commenter = await UserAsync("LEEA1TD2TP3", lastName: "Benali");
        var group = await GroupAsync(owner);
        var otherGroup = await GroupAsync(owner);
        var id = group.Community.Id;
        await AddMemberAsync(id, owner, author);
        await AddMemberAsync(id, owner, commenter);
        var post = await PostAsync(id, author.AccessToken, Text("Révisions ensemble ?"));

        var comment = await CommentOkAsync(commenter, post.Post.Id, "Hors sujet total");
        Assert.EndsWith(" B.", comment.Author.Name);
        var forAuthor = (await ThreadAsync(author.AccessToken, post.Post.Id))!;
        Assert.True(forAuthor.Comments.Single().CanDelete);
        Assert.False(forAuthor.CanModerate);
        Assert.True((await ThreadAsync(owner.AccessToken, post.Post.Id))!.CanModerate);

        Assert.Equal(HttpStatusCode.NoContent, (await ReportCommentAsync(author, comment.Id)).StatusCode);
        var scoped = await GetAsync<List<CommentQueueItem>>($"/api/interactions/comments/queue?module=Communities&scope={id}", owner.AccessToken);
        Assert.Contains(scoped, q => q.Comment.Id == comment.Id);
        Assert.Empty(await GetAsync<List<CommentQueueItem>>($"/api/interactions/comments/queue?module=Communities&scope={otherGroup.Community.Id}", owner.AccessToken));
        // L'administration voit aussi un commentaire signalé NON transmis (cas grave, équipe inactive), mais pas en tête.
        Assert.False((await GetAsync<List<CommentQueueItem>>("/api/interactions/comments/queue?module=Communities", _admin)).Single(q => q.Comment.Id == comment.Id).Priority);

        // Transmis par l'administrateur du groupe : en tête de la file de l'administration, qui le retire.
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/community-moderation/Commentaire/{comment.Id}/escalate", owner.AccessToken)).StatusCode);
        Assert.True((await GetAsync<List<CommentQueueItem>>("/api/interactions/comments/queue?module=Communities", _admin)).Single(q => q.Comment.Id == comment.Id).Priority);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{comment.Id}/moderation/remove", _admin,
            new CommentDecisionRequest(ReportReason.HorsSujet, "Hors sujet répété"))).StatusCode);
        var removed = (await ThreadAsync(commenter.AccessToken, post.Post.Id))!.Comments.Single();
        Assert.Equal((CommentDeletedBy.Moderation, "Hors sujet répété"), (removed.DeletedBy, removed.RemovalReason));
        Assert.Empty((await ThreadAsync(author.AccessToken, post.Post.Id))!.Comments);

        // Historique du groupe : transmission et retrait tracés.
        var history = await GetAsync<List<CommunityLogDto>>($"/api/communities/{id}/history", owner.AccessToken);
        Assert.Contains(history, h => h.Action == CommunityAction.Escalade);
        Assert.Contains(history, h => h.Action == CommunityAction.Retrait && h.Note == "Hors sujet répété");
    }

/// <summary>
    /// L'administration modère tout contenu SIGNALÉ d'un groupe secret, transmis ou non, avec motif et trace ; le
    /// contenu non signalé de ce groupe lui reste invisible. Un modérateur ne « supprime » pas : il retire, avec motif.
    /// </summary>
    [Fact]
    public async Task Admin_moderates_reported_content_of_a_secret_group_without_seeing_the_rest()
    {
        var owner = await UserAsync();
        var member = await UserAsync("LEEA1TD1TP2");
        var group = await GroupAsync(owner, GroupVisibility.Secret);
        var id = group.Community.Id;
        await AddMemberAsync(id, owner, member);
        var quiet = await PostAsync(id, owner.AccessToken, Text("Réunion privée"));
        var reported = await PostAsync(id, member.AccessToken, Text("Message problématique"));
        var bad = await CommentOkAsync(member, quiet.Post.Id, "Commentaire grave");

        // Rien de signalé : l'administration ne voit ni la publication ni ses commentaires.
        Assert.Null(await ThreadAsync(_admin, quiet.Post.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/posts/{quiet.Post.Id}", _admin)).StatusCode);

        // Signalés (non transmis) : l'administration les voit et décide, avec motif.
        Assert.Equal(HttpStatusCode.NoContent, (await ReportCommentAsync(owner, bad.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ReportPostAsync(owner, reported.Post.Id)).StatusCode);
        Assert.Contains(await GetAsync<List<ReportedItem>>("/api/moderation/communities", _admin), r => r.TargetId == reported.Post.Id && !r.Escalated);
        Assert.Contains(await GetAsync<List<CommentQueueItem>>("/api/interactions/comments/queue?module=Communities", _admin), q => q.Comment.Id == bad.Id);

        // « Supprimer » par un modérateur = retirer : motif obligatoire, visible par l'auteur, tracé.
        Assert.Equal("note_required", await CodeAsync(await Send(HttpMethod.Delete, $"/api/interactions/comments/{bad.Id}", _admin)));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{bad.Id}/moderation/remove", _admin,
            new CommentDecisionRequest(ReportReason.Inapproprie, "Propos graves"))).StatusCode);
        var removed = (await ThreadAsync(member.AccessToken, quiet.Post.Id))!.Comments.Single(c => c.Id == bad.Id);
        Assert.Equal((CommentDeletedBy.Moderation, "Propos graves"), (removed.DeletedBy, removed.RemovalReason));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/community-moderation/Publication/{reported.Post.Id}/remove", _admin,
            new CommunityModerationRequest(ReportReason.Inapproprie, "Contenu grave"))).StatusCode);
        var history = await GetAsync<List<CommunityLogDto>>($"/api/communities/{id}/history", _admin);
        Assert.Equal(2, history.Count(h => h.Action == CommunityAction.Retrait));
    }

    private async Task WaitAsync(Func<Task<bool>> condition)
    {
        for (var i = 0; i < 300; i++)
        {
            if (await condition()) return;
            await Task.Delay(100);
        }

        Assert.Fail("Condition non atteinte (traitement en arrière-plan).");
    }

    // ---------- Clubs ----------

    [Fact]
    public async Task Club_requests_are_validated_by_the_admin_and_names_are_unique_ignoring_case_and_accents()
    {
        var founder = await UserAsync();
        var other = await UserAsync("LEEA1TD1TP2");
        var name = Unique("Club Échecs");

        var pending = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", founder.AccessToken, Club(name)));
        Assert.Equal(CommunityStatus.EnAttente, pending.Community.Status);
        Assert.Equal(CommunityRole.Responsable, pending.Community.MyRole);

        // Invisible avant validation (ni annuaire, ni lien direct) ; nom déjà réservé (insensible à la casse et aux accents).
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/communities/{pending.Community.Id}", other.AccessToken)).StatusCode);
        Assert.DoesNotContain(pending.Community.Id, (await GetAsync<CommunityPage>("/api/communities/clubs", other.AccessToken)).Items.Select(c => c.Id));
        var duplicate = await Send(HttpMethod.Post, "/api/communities/clubs", other.AccessToken, Club(name.Replace("Club Échecs", "club ECHECS")));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("name_taken", await CodeAsync(duplicate));

        // Seule l'administration valide.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/admin/communities/{pending.Community.Id}/approve", founder.AccessToken)).StatusCode);
        var approved = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{pending.Community.Id}/approve", _admin));
        Assert.Equal(CommunityStatus.Actif, approved.Community.Status);
        var found = await GetAsync<CommunityPage>($"/api/communities/clubs?q={Uri.EscapeDataString("echecs")}", other.AccessToken);
        Assert.Contains(pending.Community.Id, found.Items.Select(c => c.Id));
        var bySlug = await GetAsync<CommunityDetail>($"/api/communities/clubs/by-slug/{approved.Community.Slug}", other.AccessToken);
        Assert.True(bySlug.ContentVisible);

        // Refus avec motif : le demandeur voit le motif, le nom redevient libre.
        var refusedName = Unique("Club Refusé");
        var refused = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", other.AccessToken, Club(refusedName)));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/api/admin/communities/{refused.Community.Id}/reject", _admin, new DecisionRequest(null))).StatusCode);
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{refused.Community.Id}/reject", _admin, new DecisionRequest("Doublon d'un club existant")));
        var mine = await GetAsync<List<CommunityDetail>>("/api/communities/clubs/requests", other.AccessToken);
        Assert.Equal("Doublon d'un club existant", mine.Single(c => c.Community.Id == refused.Community.Id).StatusReason);
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", founder.AccessToken, Club(refusedName)));
    }

    [Fact]
    public async Task Club_followers_and_declared_members_are_independent_and_confirmed_members_show_on_the_profile()
    {
        var owner = await UserAsync();
        var student = await UserAsync("LEEA1TD2TP3");
        var club = await ApprovedClubAsync(owner);
        var id = club.Community.Id;

        var followed = await OkAsync<CommunityDetail>(await Send(HttpMethod.Put, $"/api/communities/{id}/follow", student.AccessToken));
        Assert.True(followed.Community.IFollow);
        Assert.Equal(1, followed.Community.FollowerCount);
        await Send(HttpMethod.Put, $"/api/communities/{id}/follow", student.AccessToken); // idempotent
        Assert.Equal(1, (await GetAsync<CommunityDetail>($"/api/communities/{id}", student.AccessToken)).Community.FollowerCount);

        var declared = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/communities/{id}/membership", student.AccessToken, new MembershipRequest("Trésorier")));
        Assert.Equal(Membership.Declare, declared.Community.MyMembership);
        Assert.DoesNotContain(student.User.Id, (await GetAsync<List<PersonDto>>($"/api/communities/{id}/people", student.AccessToken)).Select(p => p.UserId));
        Assert.Empty(await GetAsync<List<MyClubDto>>("/api/me/clubs", student.AccessToken));

        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/communities/{id}/people/{student.User.Id}/confirm", student.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/communities/{id}/people/{student.User.Id}/confirm", owner.AccessToken)).StatusCode);
        var member = (await GetAsync<List<PersonDto>>($"/api/communities/{id}/people", student.AccessToken)).Single(p => p.UserId == student.User.Id);
        Assert.Equal("Trésorier", member.Position);
        Assert.Equal("Trésorier", Assert.Single(await GetAsync<List<MyClubDto>>("/api/me/clubs", student.AccessToken)).Position);

        // Ne plus suivre ne retire pas l'appartenance (indépendants).
        await Send(HttpMethod.Delete, $"/api/communities/{id}/follow", student.AccessToken);
        var after = await GetAsync<CommunityDetail>($"/api/communities/{id}", student.AccessToken);
        Assert.False(after.Community.IFollow);
        Assert.Equal(Membership.Confirme, after.Community.MyMembership);
    }

    // ---------- Cas limites ----------

    [Fact]
    public async Task Owner_cannot_leave_without_transferring_the_role()
    {
        var owner = await UserAsync();
        var member = await UserAsync("LEEA1TD1TP2");
        var group = await GroupAsync(owner);
        var id = group.Community.Id;
        await AddMemberAsync(id, owner, member);

        var leave = await Send(HttpMethod.Post, $"/api/communities/{id}/leave", owner.AccessToken);
        Assert.Equal(HttpStatusCode.Conflict, leave.StatusCode);
        Assert.Equal("must_transfer", await CodeAsync(leave));

        // Passation vers un membre confirmé : l'ancien créateur devient administrateur et peut partir.
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/api/communities/{id}/transfer", owner.AccessToken, new TransferRequest(Guid.NewGuid()))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/communities/{id}/transfer", owner.AccessToken, new TransferRequest(member.User.Id))).StatusCode);
        Assert.Equal(CommunityRole.Admin, (await GetAsync<CommunityDetail>($"/api/communities/{id}", owner.AccessToken)).Community.MyRole);
        Assert.Equal(CommunityRole.Responsable, (await GetAsync<CommunityDetail>($"/api/communities/{id}", member.AccessToken)).Community.MyRole);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/communities/{id}/leave", owner.AccessToken)).StatusCode);
        Assert.Equal("must_transfer", await CodeAsync(await Send(HttpMethod.Post, $"/api/communities/{id}/leave", member.AccessToken)));
    }

    [Fact]
    public async Task Suspended_accounts_disappear_from_member_lists_but_keep_their_roles()
    {
        var owner = await UserAsync();
        var admin = await UserAsync("LEEA1TD1TP2");
        var group = await GroupAsync(owner);
        var id = group.Community.Id;
        await AddMemberAsync(id, owner, admin);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, $"/api/communities/{id}/people/{admin.User.Id}/role", owner.AccessToken, new RoleRequest(CommunityRole.Admin))).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/admin/users/{admin.User.Id}/suspend", _admin)).StatusCode);
        Assert.DoesNotContain(admin.User.Id, (await GetAsync<List<PersonDto>>($"/api/communities/{id}/people", owner.AccessToken)).Select(p => p.UserId));

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/admin/users/{admin.User.Id}/reactivate", _admin)).StatusCode);
        var back = (await GetAsync<List<PersonDto>>($"/api/communities/{id}/people", owner.AccessToken)).Single(p => p.UserId == admin.User.Id);
        Assert.Equal(CommunityRole.Admin, back.Role);
    }

    [Fact]
    public async Task Member_removed_from_a_secret_group_gets_404_everywhere_and_visible_groups_block_rejoining_30_days()
    {
        var owner = await UserAsync();
        var member = await UserAsync("LEEA1TD1TP2");
        var outsider = await UserAsync("LEEA1TD2TP3");
        var secret = await GroupAsync(owner, GroupVisibility.Secret);
        var id = secret.Community.Id;

        // Introuvable par recherche et par lien direct pour un non-membre.
        Assert.DoesNotContain(id, (await GetAsync<List<CommunitySummary>>("/api/communities/groups", outsider.AccessToken)).Select(g => g.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/communities/{id}", outsider.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, $"/api/communities/{id}/join", outsider.AccessToken)).StatusCode);

        await AddMemberAsync(id, owner, member);
        var post = await PostAsync(id, owner.AccessToken, Text("Réunion jeudi"));
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/posts/{post.Post.Id}", member.AccessToken)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/communities/{id}/people/{member.User.Id}/remove", owner.AccessToken)).StatusCode);
        foreach (var url in new[] { $"/api/communities/{id}", $"/api/communities/{id}/posts", $"/api/posts/{post.Post.Id}", $"/api/communities/{id}/people" })
        {
            Assert.True((await Send(HttpMethod.Get, url, member.AccessToken)).StatusCode == HttpStatusCode.NotFound, url);
        }

        Assert.Null(await ThreadAsync(member.AccessToken, post.Post.Id)); // commentaires : contenu absent = interdit

        // Groupe visible : 30 jours avant de pouvoir redemander.
        var visible = await GroupAsync(owner);
        await AddMemberAsync(visible.Community.Id, owner, member);
        await Send(HttpMethod.Post, $"/api/communities/{visible.Community.Id}/people/{member.User.Id}/remove", owner.AccessToken);
        var again = await Send(HttpMethod.Post, $"/api/communities/{visible.Community.Id}/join", member.AccessToken);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("rejoin_blocked", await CodeAsync(again));
        Assert.False((await GetAsync<CommunityDetail>($"/api/communities/{visible.Community.Id}", member.AccessToken)).ContentVisible);
    }

    [Fact]
    public async Task Invitations_and_join_requests_are_idempotent_and_limited_to_50_per_day()
    {
        var owner = await UserAsync();
        var guest = await UserAsync("LEEA1TD1TP2");
        var asker = await UserAsync("LEEA1TD2TP3");
        var group = await GroupAsync(owner);
        var id = group.Community.Id;

        Assert.Equal("Invited", Assert.Single(await OkAsync<List<InviteResult>>(await Send(HttpMethod.Post, $"/api/communities/{id}/invitations", owner.AccessToken, new InviteRequest([guest.User.Id])))).Outcome);
        Assert.Equal("AlreadyInvited", Assert.Single(await OkAsync<List<InviteResult>>(await Send(HttpMethod.Post, $"/api/communities/{id}/invitations", owner.AccessToken, new InviteRequest([guest.User.Id])))).Outcome);
        Assert.Single(await GetAsync<List<InvitationDto>>("/api/communities/invitations", guest.AccessToken), i => i.Group.Id == id);

        // Ignorer définitivement : plus aucune invitation de ce groupe.
        await Send(HttpMethod.Post, $"/api/communities/{id}/invitation/ignore", guest.AccessToken);
        Assert.Equal("Unavailable", Assert.Single(await OkAsync<List<InviteResult>>(await Send(HttpMethod.Post, $"/api/communities/{id}/invitations", owner.AccessToken, new InviteRequest([guest.User.Id])))).Outcome);

        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(Membership.Demande, (await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/communities/{id}/join", asker.AccessToken))).Community.MyMembership);
        }

        Assert.Single(await GetAsync<List<PersonDto>>($"/api/communities/{id}/people?status=Demande", owner.AccessToken));

        // 50 invitations envoyées aujourd'hui (posées en base) : la suivante est refusée.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
            for (var i = 0; i < 50; i++)
            {
                db.People.Add(new CommunityPerson { CommunityId = id, UserId = Guid.NewGuid(), Membership = Membership.Invite, InvitedBy = owner.User.Id, InvitedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            }

            await db.SaveChangesAsync();
        }

        var newcomer = await UserAsync("MPI1TD1TP1");
        var limited = await Send(HttpMethod.Post, $"/api/communities/{id}/invitations", owner.AccessToken, new InviteRequest([newcomer.User.Id]));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public async Task Rights_are_checked_in_the_database_on_every_action_not_only_in_the_token()
    {
        var owner = await UserAsync();
        var admin = await UserAsync("LEEA1TD1TP2");
        var group = await GroupAsync(owner);
        var id = group.Community.Id;
        await AddMemberAsync(id, owner, admin);
        await Send(HttpMethod.Put, $"/api/communities/{id}/people/{admin.User.Id}/role", owner.AccessToken, new RoleRequest(CommunityRole.Admin));
        var token = admin.AccessToken; // même session, jeton inchangé
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/communities/{id}/moderation", token)).StatusCode);

        await Send(HttpMethod.Put, $"/api/communities/{id}/people/{admin.User.Id}/role", owner.AccessToken, new RoleRequest(CommunityRole.Aucun));
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/communities/{id}/moderation", token)).StatusCode);

        // Compte suspendu pendant sa session : plus aucune action, même avec un jeton encore valide (401 ou 403).
        await Send(HttpMethod.Post, $"/api/admin/users/{admin.User.Id}/suspend", _admin);
        Assert.Contains((await Send(HttpMethod.Get, "/api/communities/groups/mine", token)).StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        await Send(HttpMethod.Post, $"/api/admin/users/{admin.User.Id}/reactivate", _admin);
    }

    /// <summary>Une grande photo (4 000 × 3 000) est réduite à 1 280 px en WebP à l'envoi : jamais servie en pleine taille.</summary>
    [Fact]
    public async Task Large_photos_are_resized_to_webp_on_upload()
    {
        var owner = await UserAsync();
        var group = await GroupAsync(owner);
        using var bitmap = new SKBitmap(4000, 3000);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.Coral);
        var big = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Jpeg, 95).ToArray();

        var image = await OkAsync<UploadedImageResponse>(await UploadAsync("/api/posts/images", owner.AccessToken, group.Community.Id, big, "grande.jpg"));
        var stored = factory.Storage.Objects.Single(o => o.Key.Contains(image.ImageId.ToString("N")));
        Assert.EndsWith(".webp", stored.Key);
        using var decoded = SKBitmap.Decode(stored.Value);
        Assert.Equal((1280, 960), (decoded.Width, decoded.Height));
    }

    [Fact]
    public async Task Deleting_a_group_is_logical_and_its_files_are_cleaned_afterwards()
    {
        var owner = await UserAsync();
        var group = await GroupAsync(owner);
        var id = group.Community.Id;
        var image = await OkAsync<UploadedImageResponse>(await UploadAsync("/api/posts/images", owner.AccessToken, id, Photo(), "photo.jpg"));
        await PostAsync(id, owner.AccessToken, new PostRequest("Photo de groupe", [image.ImageId], null, null));
        var key = factory.Storage.Objects.Keys.Single(k => k.Contains(image.ImageId.ToString("N")));

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/communities/{id}", owner.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/communities/{id}", owner.AccessToken)).StatusCode);
        Assert.True(factory.Storage.Objects.ContainsKey(key)); // pas encore effacé

        var maintenance = factory.Services.GetServices<IHostedService>().OfType<CommunityMaintenanceService>().Single();
        await maintenance.RunAsync(CancellationToken.None);
        Assert.False(factory.Storage.Objects.ContainsKey(key));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
        var stored = await db.Communities.SingleAsync(c => c.Id == id);
        Assert.Equal(CommunityStatus.Supprime, stored.Status); // la ligne et la trace restent
        Assert.True(stored.FilesPurged);
        Assert.Contains(await db.Logs.Where(l => l.CommunityId == id).Select(l => l.Action).ToListAsync(), a => a == CommunityAction.Suppression);
    }

    [Fact]
    public async Task A_failed_video_does_not_block_the_next_ones_and_the_quota_counts_the_final_size()
    {
        var owner = await UserAsync();
        var club = await ApprovedClubAsync(owner);
        var id = club.Community.Id;

        var broken = await OkAsync<UploadedVideoResponse>(await UploadAsync("/api/posts/videos", owner.AccessToken, id, FakeVideoTranscoder.Video(20, fail: true), "a.mp4"));
        var good = await OkAsync<UploadedVideoResponse>(await UploadAsync("/api/posts/videos", owner.AccessToken, id, FakeVideoTranscoder.Video(40, padding: 4000), "b.mp4"));
        var post = await PostAsync(id, owner.AccessToken, new PostRequest("Résumé du tournoi", null, good.VideoId, null));

        await WaitAsync(async () => (await GetAsync<PostDto>($"/api/posts/{post.Post.Id}", owner.AccessToken)).Status == PostStatus.Visible);
        var ready = await GetAsync<PostDto>($"/api/posts/{post.Post.Id}", owner.AccessToken);
        Assert.Equal("Fichier", ready.Post.Video!.Source);
        Assert.NotNull(ready.Post.Video.ThumbnailUrl);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunitiesDbContext>();
        var failed = await db.Media.SingleAsync(m => m.Id == broken.VideoId);
        var done = await db.Media.SingleAsync(m => m.Id == good.VideoId);
        Assert.Equal(VideoState.Echec, failed.VideoState);
        Assert.Contains("corrompu", failed.Error);
        Assert.NotNull(failed.RawKey); // original gardé 24 h
        Assert.Equal(VideoState.Prete, done.VideoState);
        Assert.Null(done.RawKey);      // original supprimé après réussite
        Assert.DoesNotContain(factory.Storage.Objects.Keys, k => k.Contains($"raw/{good.VideoId:N}"));
        Assert.Equal(done.SizeBytes, (await db.Communities.SingleAsync(c => c.Id == id)).VideoUsedBytes);
        Assert.True(done.SizeBytes < done.RawSizeBytes);

        // La vidéo en échec ne peut pas être publiée ; la publication suivante n'est pas bloquée.
        Assert.Equal("video_failed", await CodeAsync(await Send(HttpMethod.Post, $"/api/communities/{id}/posts", owner.AccessToken, new PostRequest("x", null, broken.VideoId, null))));
    }

    [Fact]
    public async Task Video_rules_two_minutes_clubs_only_official_links_and_events()
    {
        var owner = await UserAsync();
        var reader = await UserAsync("LEEA1TD2TP3");
        var club = await ApprovedClubAsync(owner);
        var group = await GroupAsync(owner);

        Assert.Equal("video_too_long", await CodeAsync(await UploadAsync("/api/posts/videos", owner.AccessToken, club.Community.Id, FakeVideoTranscoder.Video(150), "long.mp4")));
        Assert.Equal("unreadable_video", await CodeAsync(await UploadAsync("/api/posts/videos", owner.AccessToken, club.Community.Id, "pas une vidéo"u8.ToArray(), "x.mp4")));
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync("/api/posts/videos", owner.AccessToken, group.Community.Id, FakeVideoTranscoder.Video(10), "g.mp4")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await UploadAsync("/api/posts/videos", reader.AccessToken, club.Community.Id, FakeVideoTranscoder.Video(10), "r.mp4")).StatusCode);

        // Liens : domaines officiels seulement (tout le monde, groupes compris).
        Assert.Equal("invalid_video_link", await CodeAsync(await Send(HttpMethod.Post, $"/api/communities/{group.Community.Id}/posts", owner.AccessToken,
            new PostRequest("Regardez", null, null, "https://youtube.com.evil.example/watch?v=dQw4w9WgXcQ"))));
        var yt = await PostAsync(group.Community.Id, owner.AccessToken, new PostRequest("Regardez", null, null, "https://youtu.be/dQw4w9WgXcQ"));
        Assert.Equal(("YouTube", "dQw4w9WgXcQ"), (yt.Post.Video!.Source, yt.Post.Video.Ref));

        // Événement (clubs) : « Ça m'intéresse » idempotent avec compteur.
        Assert.Equal("events_clubs_only", await CodeAsync(await Send(HttpMethod.Post, $"/api/communities/{group.Community.Id}/posts", owner.AccessToken,
            new PostRequest("Soirée", null, null, null, PostKind.Evenement, DateTimeOffset.UtcNow.AddDays(3), "Amphi A"))));
        var ev = await PostAsync(club.Community.Id, owner.AccessToken, new PostRequest("Tournoi d'échecs", null, null, null, PostKind.Evenement, DateTimeOffset.UtcNow.AddDays(3), "Foyer"));
        await Send(HttpMethod.Put, $"/api/posts/{ev.Post.Id}/interest", reader.AccessToken);
        var interested = await OkAsync<PostDto>(await Send(HttpMethod.Put, $"/api/posts/{ev.Post.Id}/interest", reader.AccessToken));
        Assert.Equal(1, interested.Post.Event!.InterestedCount);
        Assert.True(interested.Post.Event.InterestedByMe);
    }

    [Fact]
    public async Task Group_limit_user_search_rules_and_hidden_profiles()
    {
        var owner = await UserAsync();
        for (var i = 0; i < 10; i++) await GroupAsync(owner);
        var eleventh = await Send(HttpMethod.Post, "/api/communities/groups", owner.AccessToken, Group(Unique("Encore")));
        Assert.Equal("group_limit", await CodeAsync(eleventh));

        var lastName = "Zarrouk" + Guid.NewGuid().ToString("N")[..6];
        var findable = await UserAsync("LEEA1TD1TP2", lastName);
        var me = await _api.GetMeAsync(findable);
        Assert.Equal("query_too_short", await CodeAsync(await Send(HttpMethod.Get, "/api/users/search?q=ab", owner.AccessToken)));
        var raw = await (await Send(HttpMethod.Get, $"/api/users/search?q={Uri.EscapeDataString(me.LastName)}", owner.AccessToken)).Content.ReadAsStringAsync();
        Assert.Contains(findable.User.Id.ToString(), raw);
        Assert.DoesNotContain("@", raw); // jamais d'adresse e-mail
        Assert.True((await GetAsync<List<UserSearchResult>>($"/api/users/search?q={Uri.EscapeDataString(me.LastName)}", owner.AccessToken)).Count <= 10);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, "/api/me/search-visibility", findable.AccessToken, new FsmHub.Modules.Identity.Application.SearchVisibilityRequest(true))).StatusCode);
        Assert.DoesNotContain(findable.User.Id, (await GetAsync<List<UserSearchResult>>($"/api/users/search?q={Uri.EscapeDataString(me.LastName)}", owner.AccessToken)).Select(u => u.UserId));

        // 30 recherches par heure et par compte.
        var searcher = await UserAsync("LEEA1TD2TP3");
        HttpStatusCode last = HttpStatusCode.OK;
        for (var i = 0; i < 31; i++) last = (await Send(HttpMethod.Get, "/api/users/search?q=xyz", searcher.AccessToken)).StatusCode;
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    // ---------- Fil, modération ----------

    [Fact]
    public async Task Feed_shows_followed_clubs_and_my_groups_with_a_clubs_and_groups_filter()
    {
        var owner = await UserAsync();
        var reader = await UserAsync("LEEA1TD2TP3");
        var club = await ApprovedClubAsync(owner);
        var group = await GroupAsync(owner);
        var clubPost = await PostAsync(club.Community.Id, owner.AccessToken, Text("Bienvenue au club !"));
        var groupPost = await PostAsync(group.Community.Id, owner.AccessToken, Text("Rendez-vous à la BU"));

        var before = await GetAsync<FeedPage>("/api/feed?type=Communautes", reader.AccessToken);
        Assert.DoesNotContain(before.Items, i => i.Post?.Id == clubPost.Post.Id || i.Post?.Id == groupPost.Post.Id);

        await Send(HttpMethod.Put, $"/api/communities/{club.Community.Id}/follow", reader.AccessToken);
        await AddMemberAsync(group.Community.Id, owner, reader);
        var feed = await GetAsync<FeedPage>("/api/feed?type=Communautes", reader.AccessToken);
        Assert.Contains(feed.Items, i => i.Type == FeedItemType.Publication && i.Post!.Id == clubPost.Post.Id && i.Post.CommunityKind == "Club");
        Assert.Contains(feed.Items, i => i.Post?.Id == groupPost.Post.Id);
        Assert.All(feed.Items, i => Assert.Equal(FeedItemType.Publication, i.Type));
        Assert.DoesNotContain((await GetAsync<FeedPage>("/api/feed?type=Annonces", reader.AccessToken)).Items, i => i.Post is not null);
    }

    [Fact]
    public async Task Group_admins_moderate_first_then_escalate_and_the_admin_suspends_and_reassigns_ownership()
    {
        var owner = await UserAsync();
        var members = new[] { await UserAsync("LEEA1TD1TP2"), await UserAsync("LEEA1TD2TP3"), await UserAsync("MPI1TD1TP1") };
        var group = await GroupAsync(owner);
        var id = group.Community.Id;
        foreach (var m in members) await AddMemberAsync(id, owner, m);
        var bad = await PostAsync(id, members[0].AccessToken, Text("Contenu inapproprié"));

        foreach (var m in members[1..].Append(owner))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await ReportPostAsync(m, bad.Post.Id)).StatusCode);
        }

        // Masquée à 3 signalements, dans la file des admins du groupe.
        Assert.Equal(PostStatus.Masquee, (await GetAsync<PostDto>($"/api/posts/{bad.Post.Id}", owner.AccessToken)).Status);
        Assert.Contains((await GetAsync<List<ReportedItem>>($"/api/communities/{id}/moderation", owner.AccessToken)), r => r.TargetId == bad.Post.Id);
        // Dans la file de l'administration aussi (tout contenu signalé), mais pas encore en tête : non transmis.
        Assert.False((await GetAsync<List<ReportedItem>>("/api/moderation/communities", _admin)).Single(r => r.TargetId == bad.Post.Id).Escalated);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/community-moderation/Publication/{bad.Post.Id}/escalate", owner.AccessToken)).StatusCode);
        var escalated = (await GetAsync<List<ReportedItem>>("/api/moderation/communities", _admin)).Single(r => r.TargetId == bad.Post.Id);
        Assert.True(escalated.Escalated);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/community-moderation/Publication/{bad.Post.Id}/remove", _admin,
            new CommunityModerationRequest(ReportReason.Inapproprie, "Propos insultants"))).StatusCode);

        // Suspension par l'administration : contenu masqué, trace conservée, puis réactivation.
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{id}/suspend", _admin, new DecisionRequest("Enquête en cours")));
        Assert.Empty((await GetAsync<PostPage>($"/api/communities/{id}/posts", members[1].AccessToken)).Items);
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{id}/restore", _admin, new DecisionRequest(null)));

        // Le créateur est parti : l'administration réattribue le rôle à un membre confirmé (tracé).
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(HttpMethod.Post, $"/api/admin/communities/{id}/owner", _admin, new FsmHub.Modules.Communities.Api.OwnerRequest(Guid.NewGuid(), "Parti"))).StatusCode);
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{id}/owner", _admin, new FsmHub.Modules.Communities.Api.OwnerRequest(members[1].User.Id, "Créateur diplômé")));
        Assert.Equal(CommunityRole.Responsable, (await GetAsync<CommunityDetail>($"/api/communities/{id}", members[1].AccessToken)).Community.MyRole);
        var history = await GetAsync<List<CommunityLogDto>>($"/api/communities/{id}/history", _admin);
        Assert.Contains(history, h => h.Action == CommunityAction.Passation && h.Note == "Créateur diplômé");
        Assert.Contains(history, h => h.Action == CommunityAction.Suspension && h.Note == "Enquête en cours");
        Assert.Contains(history, h => h.Action == CommunityAction.Escalade);
    }
}
