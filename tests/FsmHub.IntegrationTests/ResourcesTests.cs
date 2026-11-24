using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Groups.Infrastructure;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;
using FsmHub.Modules.Resources.Application;
using FsmHub.Modules.Resources.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace FsmHub.IntegrationTests;

/// <summary>Ressources : dépôt, doublons, photos → PDF, droits, recherche, signalements, modération, limites.</summary>
[Collection(EduPageCollection.Name)]
public sealed class ResourcesTests(EduPageApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _adminToken = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _adminToken = (await _api.LoginAdminAsync()).AccessToken;
        // Classes + emploi du temps (source des matières).
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _adminToken)).StatusCode);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Aides ----------

    private async Task<Guid> GroupAsync(string program, int level, int index = 0)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupsDbContext>();
        return await db.Groups.Where(g => g.Program == program && g.Level == level && g.IsActive)
            .OrderBy(g => g.FullName).Skip(index).Select(g => g.Id).FirstAsync();
    }

    private async Task<TestSession> VerifiedStudentAsync(int level = 1, int classIndex = 0, string program = "LSI")
    {
        var session = await _api.RegisterAsync(await GroupAsync(program, level, classIndex));
        await _api.VerifyWithUniversityEmailAsync(session);
        return session;
    }

    private async Task<TestSession> DelegateAsync(string program = "LSI", int level = 1)
    {
        var session = await VerifiedStudentAsync(level, classIndex: 1, program);
        var promote = await _api.SendAsync(HttpMethod.Put, $"/api/admin/users/{session.User.Id}/role", new ChangeRoleRequest(UserRole.Delegue), _adminToken);
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _api.RefreshAsync(session)).StatusCode);
        return session;
    }

    private static byte[] Pdf(string marker) => Encoding.ASCII.GetBytes($"%PDF-1.4\n% {marker}\n1 0 obj << /Type /Page >> endobj\n%%EOF");

    private static byte[] Photo(SKColor color)
    {
        using var bitmap = new SKBitmap(300, 400);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(color);
        return SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Jpeg, 90).ToArray();
    }

    private async Task<HttpResponseMessage> UploadAsync(string token, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files)
        {
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", name);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/resources/files") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await factory.CreateClient().SendAsync(request);
    }

    private async Task<UploadedFileResponse> UploadOkAsync(string token, params (string Name, byte[] Content)[] files)
    {
        var response = await UploadAsync(token, files);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<UploadedFileResponse>(Json.Options))!;
    }

    private async Task<string> SubjectAsync(string token, int level = 1)
    {
        var catalog = await GetAsync<ResourceCatalogResponse>($"/api/resources/catalog?program=LSI&level={level}", token);
        return catalog.Subjects.First(s => s.InTimetable).Key;
    }

    private Task<HttpResponseMessage> CreateAsync(string token, Guid fileId, string subject, string title = "TD 3 corrigé",
        ResourceType type = ResourceType.Corrige, int? year = 2025, ExamSession? session = ExamSession.Principale, int level = 1, bool anonymous = false) =>
        _api.SendAsync(HttpMethod.Post, "/api/resources",
            new CreateResourceRequest(fileId, "LSI", level, subject, type, year, session, title, "Exercices 1 à 4", anonymous, AcceptRules: true), token);

    private async Task<ResourceDetail> CreateOkAsync(string token, Guid fileId, string subject, string title = "TD 3 corrigé", bool anonymous = false)
    {
        var response = await CreateAsync(token, fileId, subject, title, anonymous: anonymous);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ResourceDetail>(Json.Options))!;
    }

    private async Task<T> GetAsync<T>(string url, string token)
    {
        var response = await _api.SendAsync(HttpMethod.Get, url, accessToken: token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString();

    // ---------- Scénarios ----------

    [Fact]
    public async Task Unverified_accounts_cannot_see_resources()
    {
        var unverified = await _api.RegisterAsync(await GroupAsync("LSI", 1));
        var response = await _api.SendAsync(HttpMethod.Get, "/api/resources/catalog", accessToken: unverified.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Student_deposits_then_others_search_preview_and_download()
    {
        var author = await VerifiedStudentAsync();
        var reader = await VerifiedStudentAsync(classIndex: 2);
        var subject = await SubjectAsync(author.AccessToken);

        // Les matières viennent de l'emploi du temps de LSI 1.
        var catalog = await GetAsync<ResourceCatalogResponse>("/api/resources/catalog", author.AccessToken);
        Assert.Equal(("LSI", 1), (catalog.Program, catalog.Level));
        Assert.True(catalog.CanDeposit);
        Assert.NotEmpty(catalog.Subjects);

        var uploaded = await UploadOkAsync(author.AccessToken, ("serie.pdf", Pdf(Guid.NewGuid().ToString())));
        Assert.Empty(uploaded.ExistingResources);
        var created = await CreateOkAsync(author.AccessToken, uploaded.FileId, subject, "Série d'exercices corrigée", anonymous: true);

        // Recherche plein texte : sans accents, mots partiels.
        var found = await GetAsync<ResourcePage>("/api/resources?q=serie%20exerc", reader.AccessToken);
        Assert.Contains(found.Items, i => i.Id == created.Resource.Id);
        var bySubject = await GetAsync<ResourcePage>($"/api/resources?program=LSI&level=1&subject={subject}&type=Corrige", reader.AccessToken);
        var item = Assert.Single(bySubject.Items, i => i.Id == created.Resource.Id);
        Assert.Equal("Anonyme", item.Uploader);                                // publié anonymement
        Assert.NotEqual("Anonyme", (await GetAsync<ResourceDetail>($"/api/resources/{created.Resource.Id}", author.AccessToken)).Resource.Uploader);

        // URL signées de courte durée : aperçu (inline) et téléchargement (pièce jointe).
        var preview = await GetAsync<FileUrlResponse>($"/api/resources/{created.Resource.Id}/preview", reader.AccessToken);
        Assert.Contains("inline", preview.Url);
        Assert.Contains("expires=300", preview.Url);
        for (var i = 0; i < 2; i++)
        {
            var download = await _api.SendAsync(HttpMethod.Post, $"/api/resources/{created.Resource.Id}/download", accessToken: reader.AccessToken);
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Contains("attachment", (await download.Content.ReadFromJsonAsync<FileUrlResponse>(Json.Options))!.Url);
        }

        // Compté une fois par personne.
        Assert.Equal(1, (await GetAsync<ResourceDetail>($"/api/resources/{created.Resource.Id}", reader.AccessToken)).Resource.DownloadCount);
    }

    [Fact]
    public async Task Several_photos_become_one_pdf_and_identical_files_are_stored_once()
    {
        var first = await VerifiedStudentAsync();
        var second = await VerifiedStudentAsync(classIndex: 2);
        var subject = await SubjectAsync(first.AccessToken);
        var photos = new[] { ("p1.jpg", Photo(SKColors.White)), ("p2.jpg", Photo(SKColors.LightGray)), ("p3.jpg", Photo(SKColors.Beige)) };

        var pdf = await UploadOkAsync(first.AccessToken, photos);
        Assert.Equal(FileKind.Pdf, pdf.Kind);
        Assert.Equal(3, pdf.PageCount);
        var created = await CreateOkAsync(first.AccessToken, pdf.FileId, subject, "Cours chapitre 2 (photos)");
        var blobs = factory.Storage.Objects.Count;

        // Les mêmes photos, dans le même ordre : même PDF, même empreinte → fichier existant proposé, rien de stocké en plus.
        var again = await UploadOkAsync(second.AccessToken, photos);
        Assert.Equal(pdf.FileId, again.FileId);
        Assert.Contains(again.ExistingResources, r => r.Id == created.Resource.Id);
        Assert.Equal(blobs, factory.Storage.Objects.Count);

        // Même matière, même niveau : refusé, avec la ressource existante.
        var duplicate = await CreateAsync(second.AccessToken, again.FileId, subject);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("duplicate_resource", await CodeAsync(duplicate));
    }

    [Fact]
    public async Task Fake_files_deposit_rules_and_exam_information_are_enforced()
    {
        var student = await VerifiedStudentAsync();
        var subject = await SubjectAsync(student.AccessToken);

        var fake = await UploadAsync(student.AccessToken, ("cours.pdf", Encoding.UTF8.GetBytes("je ne suis pas un PDF")));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, fake.StatusCode);

        var file = await UploadOkAsync(student.AccessToken, ("exam.pdf", Pdf(Guid.NewGuid().ToString())));
        var higherLevel = await CreateAsync(student.AccessToken, file.FileId, subject, level: 2);
        Assert.Equal(HttpStatusCode.Forbidden, higherLevel.StatusCode);

        var noYear = await CreateAsync(student.AccessToken, file.FileId, subject, type: ResourceType.Examen, year: null);
        Assert.Equal("exam_info_required", await CodeAsync(noYear));
        var future = await CreateAsync(student.AccessToken, file.FileId, subject, type: ResourceType.Examen, year: DateTime.UtcNow.Year + 1);
        Assert.Equal("exam_info_required", await CodeAsync(future));
    }

    [Fact]
    public async Task Three_reports_hide_a_resource_and_a_delegate_removes_it_with_a_trace()
    {
        var author = await VerifiedStudentAsync();
        var subject = await SubjectAsync(author.AccessToken);
        var content = Pdf(Guid.NewGuid().ToString());
        var file = await UploadOkAsync(author.AccessToken, ("livre.pdf", content));
        var created = await CreateOkAsync(author.AccessToken, file.FileId, subject, "Livre complet scanné");
        var id = created.Resource.Id;

        for (var i = 0; i < 3; i++)
        {
            var reporter = await VerifiedStudentAsync(classIndex: 2);
            var report = await _api.SendAsync(HttpMethod.Post, "/api/interactions/reports", new FsmHub.Modules.Interactions.Application.InteractionContentReport(
                new FsmHub.Modules.Interactions.Contracts.ContentRef("Resources", "Ressource", id), ReportReason.ContenuProtege, "Livre protégé"), reporter.AccessToken);
            Assert.Equal(HttpStatusCode.NoContent, report.StatusCode);
        }

        // Masquée automatiquement : invisible dans les listes, visible par son auteur.
        var hidden = await GetAsync<ResourceDetail>($"/api/resources/{id}", author.AccessToken);
        Assert.Equal(ResourceStatus.Masquee, hidden.Resource.Status);
        var list = await GetAsync<ResourcePage>($"/api/resources?program=LSI&level=1&subject={subject}", author.AccessToken);
        Assert.DoesNotContain(list.Items, i => i.Id == id);

        // Un délégué d'une autre filière / d'un autre niveau ne peut pas modérer.
        var otherDelegate = await DelegateAsync("LGLSI", 2);
        var forbidden = await _api.SendAsync(HttpMethod.Post, $"/api/resources/{id}/moderation/remove", new ModerationRequest(ReportReason.ContenuProtege, "x"), otherDelegate.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Le délégué de LSI 1 la voit dans sa file, avec le vrai déposant, et la retire.
        var @delegate = await DelegateAsync();
        var queue = await GetAsync<List<ModerationItem>>("/api/resources/moderation", @delegate.AccessToken);
        var entry = Assert.Single(queue, q => q.Resource.Id == id);
        Assert.Equal(3, entry.Reasons[ReportReason.ContenuProtege]);
        Assert.StartsWith("Sami", entry.RealUploader);

        var remove = await _api.SendAsync(HttpMethod.Post, $"/api/resources/{id}/moderation/remove",
            new ModerationRequest(ReportReason.ContenuProtege, "Livre sous droit d'auteur"), @delegate.AccessToken);
        Assert.Equal(HttpStatusCode.OK, remove.StatusCode);

        // Trace : masquage automatique puis retrait (qui, quand, pourquoi).
        var history = await GetAsync<List<ModerationEntryDto>>($"/api/resources/{id}/moderation/history", @delegate.AccessToken);
        Assert.Equal(["Retrait", "MasquageAutomatique"], history.Select(h => h.Action));
        Assert.Equal("Livre sous droit d'auteur", history[0].Note);
        Assert.Contains("délégué", history[0].ModeratorName);

        // L'auteur voit le motif ; le fichier est effacé et ne peut plus être redéposé.
        var removed = await GetAsync<ResourceDetail>($"/api/resources/{id}", author.AccessToken);
        Assert.Equal(ResourceStatus.Retiree, removed.Resource.Status);
        Assert.Equal(0, removed.ReportCount); // signalements traités
        Assert.Equal("Livre sous droit d'auteur", removed.RemovalReason);
        var reupload = await UploadAsync(author.AccessToken, ("livre-bis.pdf", content));
        Assert.Equal("file_blocked", await CodeAsync(reupload));
    }

    [Fact]
    public async Task Daily_deposit_quota_is_twenty()
    {
        var student = await VerifiedStudentAsync();
        var subject = await SubjectAsync(student.AccessToken);
        for (var i = 0; i < ResourceLimits.DailyDeposits; i++)
        {
            var file = await UploadOkAsync(student.AccessToken, ($"f{i}.pdf", Pdf(Guid.NewGuid().ToString())));
            await CreateOkAsync(student.AccessToken, file.FileId, subject, $"Résumé numéro {i}");
        }

        var last = await UploadOkAsync(student.AccessToken, ("trop.pdf", Pdf(Guid.NewGuid().ToString())));
        var refused = await CreateAsync(student.AccessToken, last.FileId, subject, "Un de trop");
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("daily_quota", await CodeAsync(refused));
        Assert.Equal(20, (await GetAsync<QuotaResponse>("/api/resources/quota", student.AccessToken)).Used);
    }

    [Fact]
    public async Task More_than_100_file_urls_per_hour_are_refused_and_logged()
    {
        var author = await VerifiedStudentAsync();
        var file = await UploadOkAsync(author.AccessToken, ("a.pdf", Pdf(Guid.NewGuid().ToString())));
        var created = await CreateOkAsync(author.AccessToken, file.FileId, await SubjectAsync(author.AccessToken), "Résumé chapitre 1");
        var scraper = await VerifiedStudentAsync(classIndex: 2);

        for (var i = 0; i < ResourceLimits.HourlyFileUrls; i++)
        {
            var ok = await _api.SendAsync(HttpMethod.Get, $"/api/resources/{created.Resource.Id}/preview", accessToken: scraper.AccessToken);
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        }

        var blocked = await _api.SendAsync(HttpMethod.Post, $"/api/resources/{created.Resource.Id}/download", accessToken: scraper.AccessToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Contains(factory.Logs.Entries, e => e.Message.Contains("Anti-aspiration") && e.Message.Contains(scraper.User.Id.ToString("D")));
    }
}
