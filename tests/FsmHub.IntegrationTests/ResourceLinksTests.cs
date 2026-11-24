using System.Net;
using System.Net.Http.Json;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Announcements.Application;
using FsmHub.Modules.Announcements.Domain;
using FsmHub.Modules.Communities.Application;
using FsmHub.Modules.Network.Application;
using FsmHub.Modules.Network.Contracts;
using FsmHub.Modules.Resources.Domain;
using FsmHub.Modules.Resources.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>
/// « Joindre une ressource existante » à une annonce, une publication du réseau ou d'un club : un lien (aucune copie
/// du fichier), 3 au plus, ressources en ligne seulement ; une ressource retirée ensuite disparaît du lien.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ResourceLinksTests(FsmHubApiFactory factory) : IAsyncLifetime
{
    private readonly ApiDriver _api = new(factory);
    private string _admin = string.Empty;

    public async ValueTask InitializeAsync() => _admin = (await _api.LoginAdminAsync()).AccessToken;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("code").GetString();

    /// <summary>Ressource en ligne écrite directement en base (le dépôt est testé ailleurs).</summary>
    private async Task<Guid> ResourceAsync(string title, ResourceStatus status = ResourceStatus.Visible)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ResourcesDbContext>();
        var now = DateTimeOffset.UtcNow;
        var file = new StoredFile
        {
            Id = Guid.CreateVersion7(), Sha256 = Guid.NewGuid().ToString("N"), Kind = FsmHub.SharedKernel.Files.FileKind.Pdf, ContentType = "application/pdf",
            SizeBytes = 10, StorageKey = $"resources/{Guid.NewGuid():N}.pdf", OriginalName = "cours.pdf", UploadedBy = Guid.NewGuid(), CreatedAt = now, Attached = true,
        };
        var r = new Resource
        {
            Id = Guid.CreateVersion7(), Program = "LEEA", Level = 1, SubjectKey = "analyse-1", SubjectName = "Analyse 1", Type = ResourceType.Cours,
            Title = title, FileId = file.Id, File = file, UploaderId = file.UploadedBy, UploaderFirstName = "Nour", UploaderLastName = "Test",
            Status = status, CreatedAt = now, UpdatedAt = now,
        };
        db.Resources.Add(r);
        await db.SaveChangesAsync();
        return r.Id;
    }

    [Fact]
    public async Task Existing_resources_are_linked_not_copied_and_vanish_once_removed()
    {
        var course = await ResourceAsync("Cours d'analyse");
        var summary = await ResourceAsync("Résumé d'analyse");
        var removed = await ResourceAsync("Retirée", ResourceStatus.Retiree);
        var student = await _api.RegisterAsync(factory.GroupIds["LEEA1TD1TP1"]);
        await _api.VerifyWithUniversityEmailAsync(student);
        var filesBefore = factory.Storage.Objects.Count;

        // Annonce avec deux ressources jointes.
        var request = new AnnouncementRequest("Révisions", "Voir les ressources jointes.", AnnouncementCategory.Information,
            [new TargetRequest(TargetKind.Fac, null, null, null, null, null)], null, false, null, null, ResourceIds: [course, summary]);
        var ann = await OkAsync<AnnouncementDetail>(await _api.SendAsync(HttpMethod.Post, "/api/announcements", request, _admin));
        Assert.Equal([course, summary], ann.Resources.Select(r => r.Id));
        Assert.Equal("Analyse 1", ann.Resources[0].SubjectName);

        // Publication du réseau : ressource seule (sans texte) acceptée.
        var post = await OkAsync<NetworkPost>(await _api.SendAsync(HttpMethod.Post, "/api/network/posts",
            new NetworkPostRequest("", NetworkVisibility.Fsm, null, null, [course]), student.AccessToken));
        Assert.Equal(course, Assert.Single(post.Resources).Id);
        Assert.Equal(filesBefore, factory.Storage.Objects.Count); // aucun fichier copié

        // Refusé : ressource hors ligne, inconnue, ou plus de 3.
        foreach (var ids in new List<Guid>[] { [removed], [Guid.NewGuid()], [course, summary, await ResourceAsync("3"), await ResourceAsync("4")] })
        {
            var refused = await _api.SendAsync(HttpMethod.Post, "/api/network/posts", new NetworkPostRequest("Test", NetworkVisibility.Fsm, null, null, ids), student.AccessToken);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("invalid_resources", await CodeAsync(refused));
        }

        // Publication d'un groupe.
        var group = await OkAsync<CommunityDetail>(await _api.SendAsync(HttpMethod.Post, "/api/communities/groups",
            new { name = $"Révisions {Guid.NewGuid():N}"[..30], description = "Entraide", visibility = "Visible" }, student.AccessToken));
        var groupPost = await OkAsync<PostDto>(await _api.SendAsync(HttpMethod.Post, $"/api/communities/{group.Community.Id}/posts",
            new PostRequest("Le cours est ici", null, null, null, ResourceIds: [summary]), student.AccessToken));
        Assert.Equal(summary, Assert.Single(groupPost.Post.Resources).Id);

        // Ressource retirée par la modération : elle disparaît des liens, le reste est intact.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ResourcesDbContext>();
            await db.Resources.Where(r => r.Id == course).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ResourceStatus.Retiree));
        }

        var after = await OkAsync<AnnouncementDetail>(await _api.SendAsync(HttpMethod.Get, $"/api/announcements/{ann.Announcement.Id}", accessToken: student.AccessToken));
        Assert.Equal(summary, Assert.Single(after.Resources).Id);
        Assert.Empty((await OkAsync<NetworkPost>(await _api.SendAsync(HttpMethod.Get, $"/api/network/posts/{post.Id}", accessToken: student.AccessToken))).Resources);
    }
}
