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
using FsmHub.Modules.Resources.Domain;
using FsmHub.Modules.Resources.Infrastructure;
using FsmHub.Modules.Search.Application;
using FsmHub.SharedKernel.Abstractions;
using FsmHub.SharedKernel.Files;
using FsmHub.SharedKernel.Moderation;
using FsmHub.SharedKernel.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Recherche globale : un contenu interdit n'apparaît jamais (ni en suggestions ni en page complète), accents,
/// casse et fautes de frappe, anti-aspiration des personnes, limite de débit, termes absents des journaux, performance.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class SearchTests(FsmHubApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _admin = string.Empty;

    public async ValueTask InitializeAsync() => _admin = (await _api.LoginAdminAsync()).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Aides ----------

    private static string Marker() => "zq" + Guid.NewGuid().ToString("N")[..8];

    private async Task<TestSession> PersonAsync(string firstName, string lastName, string className = "LEEA1TD1TP1", bool verified = true)
    {
        var email = ApiDriver.UniqueEmail();
        var register = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
            new FsmHub.Modules.Identity.Application.RegisterRequest(firstName, lastName, email, "MotDePasse-123", "MotDePasse-123", factory.GroupIds[className]));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var session = await _api.LoginAsync(email, "MotDePasse-123");
        if (verified)
        {
            await _api.VerifyWithUniversityEmailAsync(session);
        }

        return session;
    }

    private Task<TestSession> StudentAsync(string className = "LEEA1TD1TP1") => PersonAsync("Nour", "Net" + Guid.NewGuid().ToString("N")[..8], className);

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) => _api.SendAsync(method, url, body, token);

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private async Task<SearchResponse> SuggestAsync(TestSession s, string q) =>
        await OkAsync<SearchResponse>(await Send(HttpMethod.Post, "/api/search/suggest", s.AccessToken, new SuggestRequest(q)));

    private async Task<SearchResponse> SearchAsync(TestSession s, string q, SearchType? type = null, int? page = null) =>
        await OkAsync<SearchResponse>(await Send(HttpMethod.Post, "/api/search", s.AccessToken, new SearchQueryRequest(q, type, page)));

    private static IReadOnlyList<SearchHit> Hits(SearchResponse r, SearchType type) => r.Groups.FirstOrDefault(g => g.Type == type)?.Items ?? [];

    /// <summary>Suggestions, page « Tout » et page du type : le résultat doit (ou ne doit pas) y figurer.</summary>
    private async Task AssertFoundAsync(TestSession s, string q, SearchType type, string id, bool expected)
    {
        foreach (var r in new[] { await SuggestAsync(s, q), await SearchAsync(s, q), await SearchAsync(s, q, type) })
        {
            Assert.Equal(expected, Hits(r, type).Any(h => h.Id == id));
        }
    }

    private async Task<Guid> ResourceAsync(string title, string program = "LEEA", int level = 1)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ResourcesDbContext>();
        var now = DateTimeOffset.UtcNow;
        var file = new StoredFile
        {
            Id = Guid.NewGuid(), Sha256 = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"), Kind = FileKind.Pdf, ContentType = "application/pdf",
            SizeBytes = 10, StorageKey = $"test/{Guid.NewGuid():N}.pdf", OriginalName = "x.pdf", UploadedBy = Guid.NewGuid(), CreatedAt = now, Attached = true,
        };
        var resource = new Resource
        {
            Id = Guid.NewGuid(), Program = program, Level = level, SubjectKey = "physique", SubjectName = "Physique", Type = ResourceType.Cours,
            Title = title, FileId = file.Id, File = file, UploaderId = Guid.NewGuid(), UploaderFirstName = "Test", UploaderLastName = "Test",
            Status = ResourceStatus.Visible, CreatedAt = now, UpdatedAt = now,
        };
        db.Resources.Add(resource);
        await db.SaveChangesAsync();
        return resource.Id;
    }

    private async Task ConnectAsync(TestSession a, TestSession b)
    {
        var sent = await OkAsync<SendResult>(await Send(HttpMethod.Post, "/api/connections/requests", a.AccessToken, new SendRequest(b.User.Id, null)));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/connections/requests/{sent.RequestId}/accept", b.AccessToken)).StatusCode);
    }

    private async Task<NetworkPost> PostAsync(TestSession s, string body, NetworkVisibility visibility) =>
        await OkAsync<NetworkPost>(await Send(HttpMethod.Post, "/api/network/posts", s.AccessToken, new NetworkPostRequest(body, visibility, null, null)));

    // ---------- Contenus interdits ----------

    [Fact]
    public async Task Secret_groups_appear_only_to_their_members()
    {
        var m = Marker();
        var owner = await StudentAsync();
        var viewer = await StudentAsync();
        var secret = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/groups", owner.AccessToken,
            new CommunityRequest($"Groupe {m} secret", "Révisions.", null, null, null, GroupVisibility.Secret)));
        var visible = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/groups", owner.AccessToken,
            new CommunityRequest($"Groupe {m} ouvert", "Révisions.", null, null, null, GroupVisibility.Visible)));

        await AssertFoundAsync(viewer, m, SearchType.Communautes, secret.Community.Id.ToString(), expected: false);
        await AssertFoundAsync(viewer, m, SearchType.Communautes, visible.Community.Id.ToString(), expected: true);
        await AssertFoundAsync(owner, m, SearchType.Communautes, secret.Community.Id.ToString(), expected: true);
        Assert.Equal("Groupe secret", Hits(await SuggestAsync(owner, m), SearchType.Communautes).Single(h => h.Id == secret.Community.Id.ToString()).Badge);
    }

    [Fact]
    public async Task Unverified_accounts_find_no_resource_person_group_or_announcement()
    {
        var m = Marker();
        var resource = await ResourceAsync($"Cours {m} électrostatique");
        var person = await PersonAsync("Nour", m);
        var unverified = await PersonAsync("Sami", "Nonverifie" + Guid.NewGuid().ToString("N")[..6], verified: false);
        var verified = await StudentAsync();

        await AssertFoundAsync(verified, m, SearchType.Ressources, resource.ToString(), expected: true);
        var limited = await SearchAsync(unverified, m);
        Assert.True(limited.Limited);
        Assert.Empty(limited.Groups);
        Assert.True((await SuggestAsync(unverified, m)).Limited);
        Assert.Empty((await SearchAsync(unverified, m, SearchType.Personnes)).Groups);
        Assert.Contains(Hits(await SuggestAsync(verified, m), SearchType.Personnes), h => h.Id == person.User.Id.ToString());
    }

    [Fact]
    public async Task Blocked_hidden_suspended_unverified_and_admin_accounts_never_appear()
    {
        var m = Marker();
        var viewer = await StudentAsync();
        var blocker = await PersonAsync("Bloqueur", m);
        var blockedByViewer = await PersonAsync("Bloque", m);
        var hidden = await PersonAsync("Cache", m);
        var suspended = await PersonAsync("Suspendu", m);
        var unverified = await PersonAsync("Nonverifie", m, verified: false);
        var visible = await PersonAsync("Visible", m);

        await Send(HttpMethod.Put, $"/api/blocks/{viewer.User.Id}", blocker.AccessToken);
        await Send(HttpMethod.Put, $"/api/blocks/{blockedByViewer.User.Id}", viewer.AccessToken);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Put, "/api/me/search-visibility", hidden.AccessToken,
            new FsmHub.Modules.Identity.Application.SearchVisibilityRequest(true))).StatusCode);
        await Send(HttpMethod.Post, $"/api/admin/users/{suspended.User.Id}/suspend", _admin);

        await AssertFoundAsync(viewer, m, SearchType.Personnes, visible.User.Id.ToString(), expected: true);
        foreach (var forbidden in new[] { blocker, blockedByViewer, hidden, suspended, unverified })
        {
            await AssertFoundAsync(viewer, m, SearchType.Personnes, forbidden.User.Id.ToString(), expected: false);
        }

        // Dans l'autre sens aussi : le compte qui a bloqué ne trouve pas celui qu'il a bloqué.
        await AssertFoundAsync(blocker, "Nour", SearchType.Personnes, viewer.User.Id.ToString(), expected: false);
        // Ni l'administration, ni soi-même.
        var adminMe = (await _api.GetMeAsync(await _api.LoginAdminAsync()));
        await AssertFoundAsync(viewer, $"{adminMe.FirstName} {adminMe.LastName}", SearchType.Personnes, adminMe.Id.ToString(), expected: false);
        await AssertFoundAsync(visible, m, SearchType.Personnes, visible.User.Id.ToString(), expected: false);
        // Invitations dans un groupe : même moteur, mêmes exclusions.
        var invite = await OkAsync<List<UserSearchResult>>(await Send(HttpMethod.Get, $"/api/users/search?q={m}", viewer.AccessToken));
        Assert.Contains(invite, u => u.UserId == visible.User.Id);
        Assert.DoesNotContain(invite, u => u.UserId == hidden.User.Id || u.UserId == blocker.User.Id || u.UserId == suspended.User.Id);
    }

    [Fact]
    public async Task Announcements_of_another_class_never_appear()
    {
        var m = Marker();
        var leea = await StudentAsync("LEEA1TD1TP1");
        var mpi = await StudentAsync("MPI1TD1TP1");
        var forMpi = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest($"Examen {m}", "Salle 101.", AnnouncementCategory.Examen,
                [new TargetRequest(TargetKind.Classe, null, null, null, null, factory.GroupIds["MPI1TD1TP1"])], null, false, null, null)));
        var forAll = await OkAsync<AnnouncementDetail>(await Send(HttpMethod.Post, "/api/announcements", _admin,
            new AnnouncementRequest($"Fermeture {m}", "Bibliothèque fermée.", AnnouncementCategory.Information,
                [new TargetRequest(TargetKind.Fac, null, null, null, null, null)], null, false, null, null)));

        await AssertFoundAsync(leea, m, SearchType.Annonces, forMpi.Announcement.Id.ToString(), expected: false);
        await AssertFoundAsync(mpi, m, SearchType.Annonces, forMpi.Announcement.Id.ToString(), expected: true);
        await AssertFoundAsync(leea, m, SearchType.Annonces, forAll.Announcement.Id.ToString(), expected: true);
    }

    [Fact]
    public async Task Connections_only_and_masked_posts_never_appear_to_others()
    {
        var m = Marker();
        var author = await StudentAsync();
        var stranger = await StudentAsync();
        var friend = await StudentAsync();
        await ConnectAsync(author, friend);
        var connectionsOnly = await PostAsync(author, $"Sortie {m} entre amis", NetworkVisibility.Connexions);
        var everyone = await PostAsync(author, $"Conférence {m} pour tous", NetworkVisibility.Fsm);
        var masked = await PostAsync(author, $"Contenu {m} douteux", NetworkVisibility.Fsm);
        for (var i = 0; i < ModerationRules.ReportsToHide; i++)
        {
            var reporter = await StudentAsync();
            await Send(HttpMethod.Post, "/api/interactions/reports", reporter.AccessToken,
                new FsmHub.Modules.Interactions.Application.InteractionContentReport(new("Network", "Publication", masked.Id), ReportReason.Inapproprie, null));
        }

        await AssertFoundAsync(stranger, m, SearchType.Publications, connectionsOnly.Id.ToString(), expected: false);
        await AssertFoundAsync(friend, m, SearchType.Publications, connectionsOnly.Id.ToString(), expected: true);
        await AssertFoundAsync(stranger, m, SearchType.Publications, everyone.Id.ToString(), expected: true);
        await AssertFoundAsync(stranger, m, SearchType.Publications, masked.Id.ToString(), expected: false);

        // Connexion supprimée : plus trouvable aussitôt.
        await Send(HttpMethod.Delete, $"/api/connections/{author.User.Id}", friend.AccessToken);
        await AssertFoundAsync(friend, m, SearchType.Publications, connectionsOnly.Id.ToString(), expected: false);
    }

    // ---------- Accents, casse, fautes de frappe, préfixe ----------

    [Fact]
    public async Task Search_ignores_accents_and_case_and_tolerates_typos_in_names()
    {
        var suffix = Guid.NewGuid().ToString("N")[..4];
        var viewer = await StudentAsync();
        var person = await PersonAsync("Nourhène", $"Zemzemi{suffix}");
        var club = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/clubs", viewer.AccessToken,
            new CommunityRequest($"Club Électronique {suffix}", "Ateliers de robotique et capteurs.", null, ClubCategory.Sciences, "club@example.com", null)));
        await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, $"/api/admin/communities/{club.Community.Id}/approve", _admin));
        var post = await PostAsync(person, $"Mon projet de robotique {suffix} avance bien", NetworkVisibility.Fsm);

        foreach (var q in new[] { $"NOURHENE zemzemi{suffix}", $"nourhène ZEMZEMI{suffix}", $"nourene zemzemi{suffix}", $"zemzmi{suffix}" })
        {
            Assert.Contains(Hits(await SearchAsync(viewer, q, SearchType.Personnes), SearchType.Personnes), h => h.Id == person.User.Id.ToString());
        }

        Assert.Contains(Hits(await SuggestAsync(viewer, $"ELECTRONIQUE {suffix}"), SearchType.Communautes), h => h.Id == club.Community.Id.ToString());
        Assert.Contains(Hits(await SuggestAsync(viewer, $"électro"), SearchType.Communautes), h => h.Id == club.Community.Id.ToString());
        Assert.Contains(Hits(await SuggestAsync(viewer, $"{suffix} robo"), SearchType.Publications), h => h.Id == post.Id.ToString());
        Assert.Contains(Hits(await SuggestAsync(viewer, $"ROBOTIQUE {suffix}"), SearchType.Publications), h => h.Id == post.Id.ToString());
    }

    // ---------- Anti-aspiration des personnes ----------

    [Fact]
    public async Task People_need_3_characters_and_are_capped_at_100_per_search()
    {
        var viewer = await StudentAsync();
        var two = await SuggestAsync(viewer, "No");
        Assert.True(two.PeopleTooShort);
        Assert.DoesNotContain(two.Groups, g => g.Type == SearchType.Personnes);
        Assert.Contains((await SuggestAsync(viewer, "Nou")).Groups, g => g.Type == SearchType.Personnes);

        // Page 6 (au-delà de 100 personnes) : rien, avec l'indication « affine ta recherche ».
        var beyond = await SearchAsync(viewer, "Nour", SearchType.Personnes, 6);
        Assert.True(beyond.PeopleCapped);
        Assert.Empty(Hits(beyond, SearchType.Personnes));
        Assert.True((await SearchAsync(viewer, "Nour", SearchType.Personnes, 1)).Groups.Single(g => g.Type == SearchType.Personnes).Total <= SearchService.CountCap);
    }

    [Fact]
    public async Task Over_300_people_searches_an_hour_people_are_hidden_other_types_stay_and_the_admin_sees_the_account()
    {
        var m = Marker();
        var viewer = await StudentAsync();
        var target = await PersonAsync("Cible", m);
        var group = await OkAsync<CommunityDetail>(await Send(HttpMethod.Post, "/api/communities/groups", viewer.AccessToken,
            new CommunityRequest($"Groupe {m}", "Révisions.", null, null, null, GroupVisibility.Visible)));
        var quota = factory.Services.GetRequiredService<IHourlyQuota>();
        for (var i = 0; i < SearchService.PeopleRequestsPerHour; i++)
        {
            await quota.TryAcquireAsync("search-people", viewer.User.Id, SearchService.PeopleRequestsPerHour);
        }

        var limited = await SearchAsync(viewer, m);
        Assert.True(limited.PeopleLimited);
        Assert.DoesNotContain(limited.Groups, g => g.Type == SearchType.Personnes);
        Assert.Contains(Hits(limited, SearchType.Communautes), h => h.Id == group.Community.Id.ToString());
        Assert.True((await SuggestAsync(viewer, m)).PeopleLimited);
        Assert.DoesNotContain(Hits(await SearchAsync(viewer, m, SearchType.Personnes), SearchType.Personnes), h => h.Id == target.User.Id.ToString());

        var flagged = await OkAsync<List<PeopleLimitDto>>(await Send(HttpMethod.Get, "/api/admin/search/people-limits", _admin));
        Assert.Contains(flagged, f => f.UserId == viewer.User.Id && f.Hours == 1);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, "/api/admin/search/people-limits", viewer.AccessToken)).StatusCode);
        Assert.Contains(factory.Logs.Entries, l => l.Message.Contains(viewer.User.Id.ToString()) && l.Message.Contains("plafonnée"));
    }

    [Fact]
    public async Task Searching_is_limited_to_60_per_minute_and_reserved_to_signed_in_accounts()
    {
        var viewer = await StudentAsync();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 61; i++)
        {
            codes.Add((await Send(HttpMethod.Post, "/api/search/suggest", viewer.AccessToken, new SuggestRequest("abc"))).StatusCode);
        }

        Assert.Equal(60, codes.Count(c => c == HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[^1]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.SendAsync(HttpMethod.Post, "/api/search/suggest", new SuggestRequest("abc"))).StatusCode);
    }

    [Fact]
    public async Task Search_terms_are_never_written_to_the_logs()
    {
        var m = Marker();
        var viewer = await StudentAsync();
        await SuggestAsync(viewer, $"secret {m}");
        await SearchAsync(viewer, $"secret {m}", SearchType.Personnes, 2);
        await Send(HttpMethod.Post, "/api/search", viewer.AccessToken, new { q = $"secret {m}", type = "Inconnu" }); // requête invalide
        Assert.DoesNotContain(factory.Logs.Entries, l => l.Message.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    // ---------- Performance ----------

    [Fact]
    public async Task Searching_people_and_posts_uses_the_indexes_and_stays_fast_with_5000_rows()
    {
        var viewer = await StudentAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var identity = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            await identity.Database.ExecuteSqlAsync($"""
                INSERT INTO identity.users
                SELECT (jsonb_populate_record(NULL::identity.users, to_jsonb(u) || jsonb_build_object(
                    'id', gen_random_uuid(), 'first_name', 'Perf' || g, 'last_name', 'Charge' || g,
                    'email', 'perf' || g || '-' || gen_random_uuid() || '@example.com', 'university_email', NULL))).*
                FROM identity.users u, generate_series(1, 5000) g
                WHERE u.id = {viewer.User.Id}
                """);
            await identity.Database.ExecuteSqlRawAsync("ANALYZE identity.users;");
            var network = scope.ServiceProvider.GetRequiredService<FsmHub.Modules.Network.Infrastructure.NetworkDbContext>();
            await network.Database.ExecuteSqlAsync($"""
                INSERT INTO network.posts (id, author_id, body, visibility, status, comments_enabled, like_count, comment_count, created_at)
                SELECT gen_random_uuid(), {viewer.User.Id}, 'Publication de charge numéro ' || g || ' sur la thermodynamique', 'Fsm', 'Visible', true, 0, 0, now()
                FROM generate_series(1, 5000) g
                """);
            await network.Database.ExecuteSqlRawAsync("ANALYZE network.posts;");

            // Les index sont utilisés (pas de parcours complet de la table).
            var peoplePlan = string.Join('\n', await identity.Database.SqlQueryRaw<string>("""
                EXPLAIN SELECT id FROM identity.users
                WHERE 'perf4242 charge4242' <% identity.f_unaccent(lower(first_name || ' ' || last_name))
                """).ToListAsync());
            Assert.True(peoplePlan.Contains("ix_users_name_search"), peoplePlan);
            // Plein texte : avec 5 000 lignes qui contiennent toutes le mot, un parcours complet peut être le bon choix ;
            // on vérifie que l'index s'applique bien à la requête (parcours séquentiel interdit le temps de l'EXPLAIN).
            await using var tx = await network.Database.BeginTransactionAsync();
            await network.Database.ExecuteSqlRawAsync("SET LOCAL enable_seqscan = off;");
            var postPlan = string.Join('\n', await network.Database.SqlQueryRaw<string>("""
                EXPLAIN SELECT id FROM network.posts WHERE search_vector @@ to_tsquery('french', 'thermodynamique & 4242')
                """).ToListAsync());
            Assert.True(postPlan.Contains("ix_posts_search_vector"), postPlan);
            await tx.RollbackAsync();
        }

        await SuggestAsync(viewer, "perf"); // préchauffage
        var watch = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++)
        {
            var r = await SuggestAsync(viewer, $"perf{4000 + i} charge{4000 + i}");
            Assert.Contains(Hits(r, SearchType.Personnes), h => h.Title == $"Perf{4000 + i} Charge{4000 + i}");
            Assert.NotEmpty(Hits(await SuggestAsync(viewer, $"thermodynamique {4000 + i}"), SearchType.Publications));
        }

        Assert.True(watch.ElapsedMilliseconds / 20 < 300, $"Temps moyen : {watch.ElapsedMilliseconds / 20} ms");
    }
}
