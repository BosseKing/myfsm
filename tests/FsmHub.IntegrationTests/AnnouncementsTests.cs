using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Announcements.Infrastructure;
using FsmHub.Modules.Groups.Infrastructure;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;
using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Interactions.Domain;
using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Annonces ciblées, commentaires, signalements et fil d'actualité. Classes réelles de la fixture EduPage :
/// LEEA 1 (sections A, B, C ; TD 1 à 9), LGLSI 2 et LBDAD 1 pour isoler certains scénarios.
/// </summary>
[Collection(EduPageCollection.Name)]
public sealed partial class AnnouncementsTests(EduPageApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _adminToken = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _adminToken = (await _api.LoginAdminAsync()).AccessToken;
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _adminToken)).StatusCode);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Aides ----------

    private async Task<Guid> ClassAsync(string fullName)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupsDbContext>();
        return await db.Groups.Where(g => g.FullName == fullName && g.IsActive).Select(g => g.Id).FirstAsync();
    }

    private async Task<TestSession> StudentAsync(string className)
    {
        var session = await _api.RegisterAsync(await ClassAsync(className));
        await _api.VerifyWithUniversityEmailAsync(session);
        return session;
    }

    private async Task<TestSession> DelegateAsync(string className)
    {
        var session = await StudentAsync(className);
        var promote = await _api.SendAsync(HttpMethod.Put, $"/api/admin/users/{session.User.Id}/role", new ChangeRoleRequest(UserRole.Delegue), _adminToken);
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(session)).StatusCode);
        return session;
    }

    private async Task<string> TeacherAsync()
    {
        var email = $"prof.{Guid.NewGuid():N}@example.com";
        var invite = await _api.SendAsync(HttpMethod.Post, "/api/admin/users", new InviteUserRequest("Karim", "Ben Salah", email, UserRole.Enseignant), _adminToken);
        Assert.True(invite.IsSuccessStatusCode, await invite.Content.ReadAsStringAsync());
        var mail = await factory.Emails.WaitForNextAsync(email);
        var token = Uri.UnescapeDataString(TokenPattern().Match(mail.TextBody + mail.HtmlBody).Groups[1].Value);
        const string password = "Enseignant-123";
        var accept = await _api.SendAsync(HttpMethod.Post, "/api/invitations/accept", new AcceptInvitationRequest(token, password, password));
        Assert.True(accept.IsSuccessStatusCode, await accept.Content.ReadAsStringAsync());
        return (await _api.LoginAsync(email, password)).AccessToken;
    }

    [GeneratedRegex(@"token=([A-Za-z0-9%_\-\.~]+)")]
    private static partial Regex TokenPattern();

    private static TargetRequest Fac() => new(TargetKind.Fac, null, null, null, null, null);
    private static TargetRequest Filiere(string p) => new(TargetKind.Filiere, p, null, null, null, null);
    private static TargetRequest Niveau(string p, int l) => new(TargetKind.Niveau, p, l, null, null, null);
    private static TargetRequest Section(string p, int l, string s) => new(TargetKind.Section, p, l, s, null, null);
    private static TargetRequest Td(string p, int l, int td) => new(TargetKind.Td, p, l, null, td, null);
    private static TargetRequest Classe(Guid id) => new(TargetKind.Classe, null, null, null, null, id);

    private static AnnouncementRequest Request(string title, params TargetRequest[] targets) =>
        new(title, "Bonjour à tous,\n\n- **Salle 101**\n- 10 h", AnnouncementCategory.Information, targets, null, false, null, null);

    private static AnnouncementRequest Pinned(string title, DateTimeOffset until, params TargetRequest[] targets) =>
        Request(title, targets) with { IsImportant = true, PinnedUntil = until };

    private Task<HttpResponseMessage> PublishAsync(string token, AnnouncementRequest request) =>
        _api.SendAsync(HttpMethod.Post, "/api/announcements", request, token);

    private async Task<AnnouncementDetail> PublishOkAsync(string token, AnnouncementRequest request)
    {
        var response = await PublishAsync(token, request);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<AnnouncementDetail>(Json.Options))!;
    }

    private async Task<T> GetAsync<T>(string url, string token)
    {
        var response = await _api.SendAsync(HttpMethod.Get, url, accessToken: token);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} : {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    // Commentaires et signalements : moteur d'interactions (contenu « Announcements / Annonce »).
    private static ContentRef AnnRef(Guid id) => new("Announcements", "Annonce", id);

    private Task<HttpResponseMessage> CommentAsync(string token, Guid id, string body, Guid? parentId = null) =>
        _api.SendAsync(HttpMethod.Post, "/api/interactions/comments", new NewCommentRequest(AnnRef(id), body, parentId), token);

    private async Task<InteractionComment> CommentOkAsync(string token, Guid id, string body, Guid? parentId = null)
    {
        var response = await CommentAsync(token, id, body, parentId);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<InteractionThread>(Json.Options))!.Comments.Where(c => c.IsMine && c.Body == body).OrderBy(c => c.CreatedAt).Last();
    }

    private async Task<List<InteractionComment>> CommentsAsync(string token, Guid id)
    {
        var response = await _api.SendAsync(HttpMethod.Post, "/api/interactions/threads", new ThreadsRequest([AnnRef(id)]), token);
        return (await response.Content.ReadFromJsonAsync<List<InteractionThread>>(Json.Options))!.Single().Comments.ToList();
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString();

    private static IEnumerable<Guid> Ids(FeedPage page) =>
        page.Items.Where(i => i.Announcement is not null).Select(i => i.Announcement!.Id).Concat(page.Pinned.Select(p => p.Id));

    private async Task PublishResourceAsync(string token, string program, int level, string marker)
    {
        var catalog = await GetAsync<ResourceCatalogResponse>($"/api/resources/catalog?program={program}&level={level}", token);
        var subject = catalog.Subjects.First(s => s.InTimetable).Key;
        using var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(Encoding.ASCII.GetBytes($"%PDF-1.4\n% {marker}\n%%EOF"));
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(part, "files", "cours.pdf");
        using var upload = new HttpRequestMessage(HttpMethod.Post, "/api/resources/files") { Content = form };
        upload.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var file = (await (await factory.CreateClient().SendAsync(upload)).Content.ReadFromJsonAsync<UploadedFileResponse>(Json.Options))!;
        var created = await _api.SendAsync(HttpMethod.Post, "/api/resources",
            new CreateResourceRequest(file.FileId, program, level, subject, ResourceType.Cours, null, null, $"Cours {marker}", null, false, true), token);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
    }

    // ---------- Droits de publication ----------

    [Fact]
    public async Task Unverified_accounts_and_students_cannot_publish_and_unverified_have_no_feed()
    {
        var unverified = await _api.RegisterAsync(await ClassAsync("LEEA1ATD1TP1"));
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.SendAsync(HttpMethod.Get, "/api/feed", accessToken: unverified.AccessToken)).StatusCode);

        var student = await StudentAsync("LEEA1ATD1TP1");
        var response = await PublishAsync(student.AccessToken, Request("Annonce d'étudiant", Niveau("LEEA", 1)));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("not_publisher", await CodeAsync(response));
        Assert.False((await GetAsync<PublishOptions>("/api/announcements/options", student.AccessToken)).CanPublish);
    }

    [Fact]
    public async Task Delegate_can_only_target_what_contains_their_own_class()
    {
        var delegue = await DelegateAsync("LEEA1ATD1TP1"); // LEEA 1, section A, TD 1
        var options = await GetAsync<PublishOptions>("/api/announcements/options", delegue.AccessToken);
        Assert.True(options.CanPublish);
        Assert.False(options.AnyTarget);
        Assert.Equal([TargetKind.Classe, TargetKind.Td, TargetKind.Section, TargetKind.Niveau], options.Suggested.Select(t => t.Kind));
        Assert.Equal(["LEEA1ATD1TP1", "LEEA 1 · TD 1", "LEEA 1 · Section A", "LEEA 1"], options.Suggested.Select(t => t.Label));

        // Autorisé : sa classe, son TD, sa section, son niveau (une ou plusieurs à la fois).
        var own = await ClassAsync("LEEA1ATD1TP1");
        var ok = await PublishOkAsync(delegue.AccessToken, Request("Rappel classe", Classe(own), Td("LEEA", 1, 1), Section("LEEA", 1, "A"), Niveau("LEEA", 1)));
        Assert.Equal(4, ok.TargetDetails.Count);

        // Refusé : tout ce qui ne contient pas sa classe.
        TargetRequest[] refused =
        [
            Section("LEEA", 1, "B"),                      // section qui n'est pas la sienne
            Td("LEEA", 1, 2),                             // TD de sa section, mais pas le sien
            Td("LEEA", 1, 4),                             // TD d'une autre section
            Classe(await ClassAsync("LEEA1ATD1TP2")),     // autre classe de son TD
            Filiere("LEEA"),                              // filière entière
            Niveau("LGLSI", 2),                           // autre filière
            Fac(),
        ];
        foreach (var target in refused)
        {
            var response = await PublishAsync(delegue.AccessToken, Request("Hors de ma classe", target));
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{target} : {(int)response.StatusCode}");
            Assert.Equal("target_not_allowed", await CodeAsync(response));
        }

        // Une seule cible interdite suffit à refuser toute l'annonce.
        Assert.Equal(HttpStatusCode.Forbidden, (await PublishAsync(delegue.AccessToken, Request("Mélange", Niveau("LEEA", 1), Section("LEEA", 1, "B")))).StatusCode);
    }

    [Fact]
    public async Task Only_the_admin_targets_the_whole_faculty()
    {
        var teacher = await TeacherAsync();
        var response = await PublishAsync(teacher, Request("Pour toute la fac", Fac()));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("target_not_allowed", await CodeAsync(response));

        // Enseignant : n'importe quelle filière / niveau / section / TD / classe.
        await PublishOkAsync(teacher, Request("Toute la filière", Filiere("LGLSI")));
        await PublishOkAsync(teacher, Request("Une autre section", Section("LEEA", 1, "C")));
        Assert.Equal(HttpStatusCode.BadRequest, (await PublishAsync(teacher, Request("Inconnue", Section("LEEA", 1, "Z")))).StatusCode);

        var forAll = await PublishOkAsync(_adminToken, Request("Fermeture de la fac", Fac()));
        Assert.Equal("Toute la fac", Assert.Single(forAll.TargetDetails).Label);
        // L'enseignant voit les annonces « Toute la fac ».
        Assert.Contains(forAll.Announcement.Id, Ids(await GetAsync<FeedPage>("/api/feed?type=Annonces", teacher)));
    }

    // ---------- Visibilité ----------

    [Fact]
    public async Task Students_only_see_announcements_that_concern_them()
    {
        var teacher = await TeacherAsync();
        var sectionA = await StudentAsync("LEEA1ATD2TP3");
        var sectionB = await StudentAsync("LEEA1BTD4TP7");
        var otherProgram = await StudentAsync("LGLSI2ATD1TP1");

        var forA = await PublishOkAsync(teacher, Request("TP annulé section A", Section("LEEA", 1, "A")));
        var forTd4 = await PublishOkAsync(teacher, Request("TD 4 déplacé", Td("LEEA", 1, 4)));
        var forClass = await PublishOkAsync(teacher, Request("Classe précise", Classe(await ClassAsync("LEEA1ATD2TP3"))));
        var forLevel = await PublishOkAsync(teacher, Request("Tout LEEA 1", Niveau("LEEA", 1)));
        var forAll = await PublishOkAsync(_adminToken, Request("Toute la fac", Fac()));

        var a = Ids(await GetAsync<FeedPage>("/api/feed", sectionA.AccessToken)).ToHashSet();
        var b = Ids(await GetAsync<FeedPage>("/api/feed", sectionB.AccessToken)).ToHashSet();
        var other = Ids(await GetAsync<FeedPage>("/api/feed", otherProgram.AccessToken)).ToHashSet();

        Assert.Subset(a, new HashSet<Guid> { forA.Announcement.Id, forClass.Announcement.Id, forLevel.Announcement.Id, forAll.Announcement.Id });
        Assert.DoesNotContain(forTd4.Announcement.Id, a);
        Assert.Subset(b, new HashSet<Guid> { forTd4.Announcement.Id, forLevel.Announcement.Id, forAll.Announcement.Id });
        Assert.DoesNotContain(forA.Announcement.Id, b);
        Assert.DoesNotContain(forClass.Announcement.Id, b);
        Assert.Contains(forAll.Announcement.Id, other);
        Assert.DoesNotContain(forLevel.Announcement.Id, other);

        // Le détail d'une annonce qui ne me concerne pas est introuvable.
        Assert.Equal(HttpStatusCode.NotFound,
            (await _api.SendAsync(HttpMethod.Get, $"/api/announcements/{forA.Announcement.Id}", accessToken: sectionB.AccessToken)).StatusCode);
        var detail = await GetAsync<AnnouncementDetail>($"/api/announcements/{forA.Announcement.Id}", sectionA.AccessToken);
        Assert.True(detail.CanComment);
        Assert.False(detail.CanEdit);
        Assert.Equal("Karim Ben Salah", detail.Announcement.AuthorName);
        Assert.Equal(AuthorRole.Enseignant, detail.Announcement.AuthorRole);
    }

    // ---------- Épinglage et expiration ----------

    [Fact]
    public async Task Top_three_pinned_sorted_by_author_role_then_date_and_one_pin_per_delegate()
    {
        // Date envoyée avec le fuseau de Tunis (+01:00), comme le fait le navigateur.
        var until = DateTimeOffset.UtcNow.AddDays(5).ToOffset(TimeSpan.FromHours(1));
        var delegue = await DelegateAsync("LGLSI2BTD5TP9");
        var student = await StudentAsync("LGLSI2BTD5TP10");
        var teacher = await TeacherAsync();
        var level = Niveau("LGLSI", 2);

        var byDelegate = await PublishOkAsync(delegue.AccessToken, Pinned("Épinglée délégué", until, level));
        // Un délégué : une seule annonce épinglée active à la fois.
        var second = await PublishAsync(delegue.AccessToken, Pinned("Deuxième épinglée", until, level));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("pin_limit", await CodeAsync(second));
        Assert.Equal(1, (await GetAsync<PublishOptions>("/api/announcements/options", delegue.AccessToken)).ActivePins);
        // Modifier son annonce épinglée reste possible.
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Put, $"/api/announcements/{byDelegate.Announcement.Id}",
            Pinned("Épinglée délégué (modifiée)", until, level), delegue.AccessToken)).StatusCode);

        var teacherOld = await PublishOkAsync(teacher, Pinned("Épinglée enseignant 1", until, level));
        var teacherNew = await PublishOkAsync(teacher, Pinned("Épinglée enseignant 2", until, level));
        var adminOld = await PublishOkAsync(_adminToken, Pinned("Épinglée admin 1", until, level));
        var adminNew = await PublishOkAsync(_adminToken, Pinned("Épinglée admin 2", until, level));

        var feed = await GetAsync<FeedPage>("/api/feed", student.AccessToken);
        // 3 au plus en haut : Admin, puis Enseignant, puis Délégué ; puis la plus récente d'abord.
        Assert.Equal([adminNew.Announcement.Id, adminOld.Announcement.Id, teacherNew.Announcement.Id], feed.Pinned.Select(p => p.Id));
        // Les autres épinglées apparaissent normalement dans le fil, sans doublon.
        var stream = feed.Items.Where(i => i.Announcement is not null).Select(i => i.Announcement!.Id).ToList();
        Assert.Contains(teacherOld.Announcement.Id, stream);
        Assert.Contains(byDelegate.Announcement.Id, stream);
        Assert.DoesNotContain(adminNew.Announcement.Id, stream);

        // Fin de l'épinglage du délégué : il peut en épingler une autre.
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Put, $"/api/announcements/{byDelegate.Announcement.Id}",
            Request("Plus importante", level), delegue.AccessToken)).StatusCode);
        await PublishOkAsync(delegue.AccessToken, Pinned("Nouvelle épinglée", until, level));

        // Épinglage : date obligatoire, future, 30 jours au plus.
        Assert.Equal(HttpStatusCode.BadRequest, (await PublishAsync(teacher, Request("Sans date", level) with { IsImportant = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PublishAsync(teacher, Pinned("Trop long", DateTimeOffset.UtcNow.AddDays(45), level))).StatusCode);
    }

    [Fact]
    public async Task Expired_announcements_leave_the_feed_but_stay_readable()
    {
        var teacher = await TeacherAsync();
        var student = await StudentAsync("LEEA1CTD7TP13");
        var a = await PublishOkAsync(teacher, Request("Inscriptions au club", Section("LEEA", 1, "C")) with { ExpiresAt = DateTimeOffset.UtcNow.AddDays(2).ToOffset(TimeSpan.FromHours(1)) });
        Assert.Contains(a.Announcement.Id, Ids(await GetAsync<FeedPage>("/api/feed", student.AccessToken)));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AnnouncementsDbContext>();
            await db.Announcements.Where(x => x.Id == a.Announcement.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ExpiresAt, (DateTimeOffset?)DateTimeOffset.UtcNow.AddMinutes(-1)));
        }

        Assert.DoesNotContain(a.Announcement.Id, Ids(await GetAsync<FeedPage>("/api/feed", student.AccessToken)));
        Assert.True((await GetAsync<AnnouncementDetail>($"/api/announcements/{a.Announcement.Id}", student.AccessToken)).Announcement.IsExpired);
        Assert.Contains(a.Announcement.Id, (await GetAsync<List<AnnouncementSummary>>("/api/announcements/expired", student.AccessToken)).Select(x => x.Id));
        Assert.Equal(HttpStatusCode.BadRequest,
            (await PublishAsync(teacher, Request("Déjà expirée", Section("LEEA", 1, "C")) with { ExpiresAt = DateTimeOffset.UtcNow.AddHours(-1) })).StatusCode);
    }

    // ---------- Modification, historique, suppression ----------

    [Fact]
    public async Task Author_edits_with_history_and_deletes()
    {
        var teacher = await TeacherAsync();
        var student = await StudentAsync("LEEA1BTD5TP09");
        var a = await PublishOkAsync(teacher, Request("Examen d'analyse", Niveau("LEEA", 1)) with { Category = AnnouncementCategory.Examen });
        Assert.Null(a.Announcement.EditedAt);

        var edited = await _api.SendAsync(HttpMethod.Put, $"/api/announcements/{a.Announcement.Id}",
            Request("Examen d'analyse : salle changée", Niveau("LEEA", 1)) with { Category = AnnouncementCategory.Examen }, teacher);
        var detail = (await edited.Content.ReadFromJsonAsync<AnnouncementDetail>(Json.Options))!;
        Assert.NotNull(detail.Announcement.EditedAt);
        var revisions = await GetAsync<List<RevisionDto>>($"/api/announcements/{a.Announcement.Id}/revisions", student.AccessToken);
        Assert.Equal("Examen d'analyse", Assert.Single(revisions).Title);

        // Couper les commentaires ne compte pas comme une modification du contenu.
        await _api.SendAsync(HttpMethod.Put, $"/api/announcements/{a.Announcement.Id}/comments-enabled", new CommentsEnabledRequest(false), teacher);
        Assert.Single(await GetAsync<List<RevisionDto>>($"/api/announcements/{a.Announcement.Id}/revisions", student.AccessToken));
        Assert.Equal("comments_closed", await CodeAsync(await CommentAsync(student.AccessToken, a.Announcement.Id, "Merci")));

        // Un autre compte ne peut ni modifier ni supprimer.
        Assert.Equal(HttpStatusCode.NotFound, (await _api.SendAsync(HttpMethod.Put, $"/api/announcements/{a.Announcement.Id}",
            Request("Piratée", Niveau("LEEA", 1)), _adminToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Delete, $"/api/announcements/{a.Announcement.Id}", accessToken: teacher)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _api.SendAsync(HttpMethod.Get, $"/api/announcements/{a.Announcement.Id}", accessToken: student.AccessToken)).StatusCode);
    }

    // ---------- Commentaires ----------

    [Fact]
    public async Task Comments_are_limited_to_30_per_hour()
    {
        var teacher = await TeacherAsync();
        var student = await StudentAsync("LEEA1BTD6TP11");
        var a = await PublishOkAsync(teacher, Request("Questions sur le TP", Td("LEEA", 1, 6)));
        for (var i = 1; i <= 30; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await CommentAsync(student.AccessToken, a.Announcement.Id, $"Question {i}")).StatusCode);
        }

        var tooMany = await CommentAsync(student.AccessToken, a.Announcement.Id, "Une de trop");
        Assert.Equal(HttpStatusCode.TooManyRequests, tooMany.StatusCode);
        Assert.Equal("comment_rate_limited", await CodeAsync(tooMany));
        Assert.Contains(factory.Logs.Entries, e => e.Message.Contains("Anti-spam") && e.Message.Contains(student.User.Id.ToString("D")));
        Assert.Equal(30, (await GetAsync<AnnouncementDetail>($"/api/announcements/{a.Announcement.Id}", student.AccessToken)).Announcement.CommentCount);
    }

    [Fact]
    public async Task Replies_attach_to_the_original_comment_on_one_level_only()
    {
        var teacher = await TeacherAsync();
        var student = await StudentAsync("LEEA1BTD6TP11");
        var a = await PublishOkAsync(teacher, Request("Sortie au musée", Td("LEEA", 1, 6)));
        var other = await PublishOkAsync(teacher, Request("Autre annonce", Td("LEEA", 1, 6)));
        var id = a.Announcement.Id;
        var question = await CommentOkAsync(student.AccessToken, id, "On part à quelle heure ?");
        Assert.Null(question.ParentId);
        var answer = await CommentOkAsync(teacher, id, "À 9 h devant la fac.", question.Id);
        Assert.Equal(question.Id, answer.ParentId);
        // Réponse à une réponse : rattachée au commentaire d'origine (un seul niveau).
        var thanks = await CommentOkAsync(student.AccessToken, id, "Merci !", answer.Id);
        Assert.Equal(question.Id, thanks.ParentId);
        Assert.Equal([null, question.Id, question.Id], (await CommentsAsync(student.AccessToken, id)).Select(c => c.ParentId).ToArray());

        // Parent inconnu ou d'une autre annonce : refusé.
        Assert.Equal(HttpStatusCode.NotFound, (await CommentAsync(student.AccessToken, id, "Perdu", Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CommentAsync(student.AccessToken, other.Announcement.Id, "Mauvais fil", question.Id)).StatusCode);
    }

    [Fact]
    public async Task Reported_comments_are_hidden_at_three_then_moderated_by_the_level_delegate()
    {
        var teacher = await TeacherAsync();
        var author = await StudentAsync("LEEA1BTD6TP12");
        var reporters = new[] { await StudentAsync("LEEA1BTD6TP11"), await StudentAsync("LEEA1BTD4TP8"), await StudentAsync("LEEA1BTD5TP10") };
        var delegue = await DelegateAsync("LEEA1CTD8TP15");      // même filière et même niveau que l'auteur
        var otherDelegate = await DelegateAsync("LGLSI2ATD2TP3"); // autre niveau
        var a = await PublishOkAsync(teacher, Request("Sortie pédagogique", Niveau("LEEA", 1)));
        var id = a.Announcement.Id;
        var bad = await CommentOkAsync(author.AccessToken, id, "Message insultant");
        var other = await CommentOkAsync(author.AccessToken, id, "Hors sujet total");
        var report = new InteractionReportRequest(ReportReason.Inapproprie, "Insulte");

        Assert.Equal(HttpStatusCode.BadRequest, (await _api.SendAsync(HttpMethod.Post, $"/api/interactions/comments/{bad.Id}/reports", report, author.AccessToken)).StatusCode); // pas le sien
        foreach (var r in reporters)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Post, $"/api/interactions/comments/{bad.Id}/reports", report, r.AccessToken)).StatusCode);
        }

        // Masqué pour les lecteurs (texte caché), visible pour son auteur.
        Assert.Null((await CommentsAsync(reporters[0].AccessToken, id)).Single(c => c.Id == bad.Id).Body);
        var mine = (await CommentsAsync(author.AccessToken, id)).Single(c => c.Id == bad.Id);
        Assert.Equal((InteractionCommentStatus.Masque, "Message insultant"), (mine.Status, mine.Body));

        // File : délégué du niveau de l'auteur oui, délégué d'un autre niveau non.
        const string queue = "/api/interactions/comments/queue?module=Announcements";
        Assert.Contains(bad.Id, (await GetAsync<List<CommentQueueItem>>(queue, delegue.AccessToken)).Select(c => c.Comment.Id));
        Assert.DoesNotContain(bad.Id, (await GetAsync<List<CommentQueueItem>>(queue, otherDelegate.AccessToken)).Select(c => c.Comment.Id));
        Assert.Empty(await GetAsync<List<CommentQueueItem>>(queue, author.AccessToken));
        var decision = new CommentDecisionRequest(ReportReason.Inapproprie, "Propos insultants");
        Assert.NotEqual(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Post, $"/api/interactions/comments/{bad.Id}/moderation/remove", decision, otherDelegate.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Post, $"/api/interactions/comments/{bad.Id}/moderation/remove", decision, delegue.AccessToken)).StatusCode);
        var removed = (await CommentsAsync(author.AccessToken, id)).Single(c => c.Id == bad.Id);
        Assert.Equal((CommentDeletedBy.Moderation, "Propos insultants"), (removed.DeletedBy, removed.RemovalReason));

        // L'auteur de l'annonce supprime un commentaire sous son annonce (tracé) ; un autre étudiant ne peut pas.
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.SendAsync(HttpMethod.Delete, $"/api/interactions/comments/{other.Id}", accessToken: reporters[0].AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Delete, $"/api/interactions/comments/{other.Id}", accessToken: teacher)).StatusCode);
        Assert.Empty(await CommentsAsync(reporters[0].AccessToken, id));
        Assert.Equal(0, (await GetAsync<AnnouncementDetail>($"/api/announcements/{id}", teacher)).Announcement.CommentCount);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FsmHub.Modules.Interactions.Infrastructure.InteractionsDbContext>();
        Assert.Equal(CommentDeletedBy.AuteurContenu, (await db.Comments.SingleAsync(c => c.Id == other.Id)).DeletedBy);
        Assert.Equal(["Retrait", "MasquageAutomatique"], await db.Log.Where(l => l.TargetId == bad.Id).OrderByDescending(l => l.CreatedAt).Select(l => l.Action).ToListAsync());
        Assert.True(await db.Log.AnyAsync(l => l.TargetId == other.Id && l.Action == "Suppression"));
    }

    // ---------- Signalement d'annonces ----------

    [Fact]
    public async Task Reported_announcements_go_to_the_admin_queue_without_being_hidden()
    {
        var delegue = await DelegateAsync("LEEA1ATD3TP5");
        var readers = new[] { await StudentAsync("LEEA1ATD3TP6"), await StudentAsync("LEEA1ATD2TP4"), await StudentAsync("LEEA1BTD4TP8") };
        var a = await PublishOkAsync(delegue.AccessToken, Request("Vente de polycopiés", Niveau("LEEA", 1)));
        foreach (var r in readers)
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _api.SendAsync(HttpMethod.Post, "/api/interactions/reports",
                new InteractionContentReport(AnnRef(a.Announcement.Id), ReportReason.ContenuProtege, "Copie d'un livre"), r.AccessToken)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.Conflict, (await _api.SendAsync(HttpMethod.Post, "/api/interactions/reports",
            new InteractionContentReport(AnnRef(a.Announcement.Id), ReportReason.HorsSujet, null), readers[0].AccessToken)).StatusCode);

        // Pas de masquage automatique : toujours visible.
        Assert.Contains(a.Announcement.Id, Ids(await GetAsync<FeedPage>("/api/feed", readers[0].AccessToken)));
        Assert.True((await GetAsync<AnnouncementDetail>($"/api/announcements/{a.Announcement.Id}", readers[1].AccessToken)).ReportedByMe);

        // File de l'administration (onglet Annonces) ; interdite aux délégués.
        Assert.Equal(HttpStatusCode.Forbidden, (await _api.SendAsync(HttpMethod.Get, "/api/moderation/announcements", accessToken: delegue.AccessToken)).StatusCode);
        var queued = (await GetAsync<List<ReportedAnnouncementItem>>("/api/moderation/announcements", _adminToken)).Single(x => x.Announcement.Id == a.Announcement.Id);
        Assert.Equal(3, queued.ReportCount);
        Assert.Equal(3, queued.Reasons[ReportReason.ContenuProtege]);

        Assert.Equal(HttpStatusCode.BadRequest, (await _api.SendAsync(HttpMethod.Post, $"/api/announcements/{a.Announcement.Id}/moderation/remove",
            new ContentModerationRequest(ReportReason.ContenuProtege, ""), _adminToken)).StatusCode); // explication obligatoire
        var removed = await _api.SendAsync(HttpMethod.Post, $"/api/announcements/{a.Announcement.Id}/moderation/remove",
            new ContentModerationRequest(ReportReason.ContenuProtege, "Contenu protégé par le droit d'auteur"), _adminToken);
        Assert.Equal(AnnouncementStatus.Retiree, (await removed.Content.ReadFromJsonAsync<AnnouncementDetail>(Json.Options))!.Announcement.Status);

        Assert.Equal(HttpStatusCode.NotFound,
            (await _api.SendAsync(HttpMethod.Get, $"/api/announcements/{a.Announcement.Id}", accessToken: readers[0].AccessToken)).StatusCode);
        var forAuthor = await GetAsync<AnnouncementDetail>($"/api/announcements/{a.Announcement.Id}", delegue.AccessToken);
        Assert.Equal("Contenu protégé par le droit d'auteur", forAuthor.RemovalReason);
        var history = await GetAsync<List<ModerationLogDto>>($"/api/announcements/{a.Announcement.Id}/moderation/history", _adminToken);
        Assert.Equal("Retrait", Assert.Single(history).Action);
        Assert.DoesNotContain(a.Announcement.Id, (await GetAsync<List<ReportedAnnouncementItem>>("/api/moderation/announcements", _adminToken)).Select(x => x.Announcement.Id));
    }

    // ---------- Tableau de bord de l'administration ----------

    [Fact]
    public async Task Admin_dashboard_figures_and_full_list_are_reserved_to_the_admin()
    {
        var teacher = await TeacherAsync();
        var student = await StudentAsync("LEEA1BTD5TP10");
        var a = await PublishOkAsync(teacher, Request("Bilan de mi-semestre", Niveau("LEEA", 1)));
        await CommentOkAsync(student.AccessToken, a.Announcement.Id, "Merci");

        foreach (var url in new[] { "/api/admin/stats/announcements", "/api/admin/stats/resources", "/api/admin/stats/accounts", "/api/admin/announcements" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await _api.SendAsync(HttpMethod.Get, url, accessToken: teacher)).StatusCode);
        }

        var stats = await GetAsync<AnnouncementStatsResponse>("/api/admin/stats/announcements", _adminToken);
        Assert.True(stats.PublishedLast7Days >= 1 && stats.CommentsLast7Days >= 1);
        Assert.True(stats.PublishedLast7DaysByRole[AuthorRole.Enseignant] >= 1);
        var accounts = await GetAsync<FsmHub.Modules.Identity.Application.AccountStatsResponse>("/api/admin/stats/accounts", _adminToken);
        Assert.True(accounts.Teachers >= 1 && accounts.VerifiedStudents >= 1 && accounts.Admins >= 1);
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Get, "/api/admin/stats/resources", accessToken: _adminToken)).StatusCode);

        var found = await GetAsync<AdminAnnouncementPage>("/api/admin/announcements?q=mi-semestre", _adminToken);
        var item = Assert.Single(found.Items);
        Assert.NotNull(item.LastCommentAt);
        Assert.Empty((await GetAsync<AdminAnnouncementPage>("/api/admin/announcements?q=mi-semestre&expired=true", _adminToken)).Items);
    }

    // ---------- Fil ----------

    [Fact]
    public async Task Feed_groups_new_resources_marks_new_items_and_counts_unread()
    {
        var teacher = await TeacherAsync();
        var uploader = await StudentAsync("LEEA1CTD9TP17");
        var reader = await StudentAsync("LEEA1CTD9TP18");
        await _api.SendAsync(HttpMethod.Post, "/api/feed/seen", accessToken: reader.AccessToken);
        Assert.Equal(0, (await GetAsync<UnreadCountResponse>("/api/feed/unread-count", reader.AccessToken)).Count);

        await PublishResourceAsync(uploader.AccessToken, "LEEA", 1, $"feed-1-{Guid.NewGuid():N}");
        await PublishResourceAsync(uploader.AccessToken, "LEEA", 1, $"feed-2-{Guid.NewGuid():N}");
        var a = await PublishOkAsync(teacher, Request("TD 9 : séance de rattrapage", Td("LEEA", 1, 9)));

        Assert.Equal(3, (await GetAsync<UnreadCountResponse>("/api/feed/unread-count", reader.AccessToken)).Count);

        var feed = await GetAsync<FeedPage>("/api/feed", reader.AccessToken);
        var group = feed.Items.First(i => i.Type == FeedItemType.Ressources).Resources!;
        Assert.True(group.Count >= 2);
        Assert.True(group.NewCount >= 2);
        Assert.True(feed.Items.Single(i => i.Announcement?.Id == a.Announcement.Id).IsNew);

        // Filtres : annonces seulement, ressources seulement, par catégorie.
        Assert.All((await GetAsync<FeedPage>("/api/feed?type=Annonces", reader.AccessToken)).Items, i => Assert.Equal(FeedItemType.Annonce, i.Type));
        Assert.All((await GetAsync<FeedPage>("/api/feed?type=Ressources", reader.AccessToken)).Items, i => Assert.Equal(FeedItemType.Ressources, i.Type));
        Assert.DoesNotContain((await GetAsync<FeedPage>("/api/feed?category=Examen", reader.AccessToken)).Items, i => i.Announcement?.Id == a.Announcement.Id);

        // Visite : le compteur retombe à zéro, la page suivante garde la même référence « Nouveau ».
        var seen = await _api.SendAsync(HttpMethod.Post, "/api/feed/seen", accessToken: reader.AccessToken);
        Assert.Equal(HttpStatusCode.OK, seen.StatusCode);
        Assert.Equal(0, (await GetAsync<UnreadCountResponse>("/api/feed/unread-count", reader.AccessToken)).Count);
        Assert.False((await GetAsync<FeedPage>("/api/feed", reader.AccessToken)).Items.Single(i => i.Announcement?.Id == a.Announcement.Id).IsNew);
    }

    [Fact]
    public async Task Feed_pages_by_cursor_without_duplicates()
    {
        var teacher = await TeacherAsync();
        var student = await StudentAsync("LBDAD1-ATD1TP1");
        var published = new List<Guid>();
        for (var i = 0; i < 25; i++)
        {
            published.Add((await PublishOkAsync(teacher, Request($"Annonce {i:00}", Niveau("LBDAD", 1)))).Announcement.Id);
        }

        var first = await GetAsync<FeedPage>("/api/feed?type=Annonces", student.AccessToken);
        Assert.Equal(20, first.Items.Count);
        Assert.NotNull(first.NextCursor);
        var cursor = Uri.EscapeDataString(first.NextCursor!.Value.ToOffset(TimeSpan.FromHours(1)).ToString("O"));
        var since = Uri.EscapeDataString(first.Since.ToOffset(TimeSpan.FromHours(1)).ToString("O"));
        var second = await GetAsync<FeedPage>($"/api/feed?type=Annonces&cursor={cursor}&since={since}", student.AccessToken);
        Assert.Empty(second.Pinned);

        var all = first.Items.Concat(second.Items).Select(i => i.Announcement!.Id).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        // Les 25 annonces, du plus récent au plus ancien (les annonces « Toute la fac » d'autres tests peuvent suivre).
        Assert.Equal(published.AsEnumerable().Reverse(), all.Where(published.Contains));
    }
}
