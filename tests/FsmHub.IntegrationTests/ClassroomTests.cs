using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FsmHub.IntegrationTests.Infrastructure;
using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Classroom.Infrastructure;
using FsmHub.Modules.Groups.Infrastructure;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Domain;
using FsmHub.Modules.Interactions.Application;
using FsmHub.Modules.Interactions.Domain;
using FsmHub.Modules.Notifications.Application;
using FsmHub.Modules.Notifications.Contracts;
using FsmHub.Modules.Notifications.Domain;
using FsmHub.Modules.Notifications.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FsmHub.IntegrationTests;

/// <summary>
/// Classroom : pilote, inscription calculée (classes, code d'accès, retrait, changement de classe), date limite à la
/// seconde, statuts recalculés, groupes, confidentialité des rendus et des notes, archivage, accusé de réception
/// (SHA-256), conservation des versions, CSV neutralisé, archive ZIP, notifications, stockage.
/// </summary>
[Collection(ClassroomCollection.Name)]
public sealed partial class ClassroomTests(ClassroomApiFactory factory) : IAsyncLifetime
{
    // Classes de l'emploi du temps importé (LSI 1 : deux classes ; une classe d'une autre filière).
    private const string ClassA = "A";
    private const string ClassB = "B";
    private const string ClassC = "C";
    private readonly ApiDriver _api = new(factory);
    private readonly Dictionary<string, Guid> _classes = [];
    private string _admin = string.Empty;

    public async ValueTask InitializeAsync()
    {
        factory.EduPage.Reset();
        _admin = (await _api.LoginAdminAsync()).AccessToken;
        // Classes + emploi du temps (source du catalogue des matières), comme pour les ressources.
        Assert.Equal(HttpStatusCode.OK, (await _api.SendAsync(HttpMethod.Post, "/api/admin/edupage/sync", accessToken: _admin)).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GroupsDbContext>();
        var lsi = await db.Groups.Where(g => g.Program == "LSI" && g.Level == 1 && g.IsActive).OrderBy(g => g.FullName).Select(g => g.Id).Take(2).ToListAsync();
        _classes[ClassA] = lsi[0];
        _classes[ClassB] = lsi[1];
        _classes[ClassC] = await db.Groups.Where(g => g.Program != "LSI" && g.Program != null && g.IsActive).OrderBy(g => g.FullName).Select(g => g.Id).FirstAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ======================= Aides =======================

    private async Task<TestSession> StudentAsync(string className = ClassA, string? lastName = null)
    {
        var email = ApiDriver.UniqueEmail();
        var register = await _api.SendAsync(HttpMethod.Post, "/api/auth/register",
            new RegisterRequest("Sami", lastName ?? "Cours" + Guid.NewGuid().ToString("N")[..6], email, "MotDePasse-123", "MotDePasse-123", _classes[className]));
        Assert.Equal(HttpStatusCode.Created, register.StatusCode);
        var session = await _api.LoginAsync(email, "MotDePasse-123");
        await _api.VerifyWithUniversityEmailAsync(session);
        return session;
    }

    private async Task<TestSession> TeacherAsync(bool pilot = true)
    {
        var email = $"prof.{Guid.NewGuid():N}@example.com";
        var invite = await _api.SendAsync(HttpMethod.Post, "/api/admin/users", new InviteUserRequest("Leila", "Prof" + Guid.NewGuid().ToString("N")[..5], email, UserRole.Enseignant), _admin);
        Assert.True(invite.IsSuccessStatusCode, await invite.Content.ReadAsStringAsync());
        var mail = await factory.Emails.WaitForNextAsync(email);
        var token = Uri.UnescapeDataString(TokenPattern().Match(mail.TextBody + mail.HtmlBody).Groups[1].Value);
        const string password = "Enseignant-123";
        Assert.True((await _api.SendAsync(HttpMethod.Post, "/api/invitations/accept", new AcceptInvitationRequest(token, password, password))).IsSuccessStatusCode);
        var session = await _api.LoginAsync(email, password);
        if (pilot)
        {
            await OkAsync<List<PilotTeacherDto>>(await Send(HttpMethod.Put, $"/api/admin/classroom/pilots/{session.User.Id}", _admin));
        }

        return session;
    }

    [GeneratedRegex(@"token=([A-Za-z0-9%_\-\.~]+)")]
    private static partial Regex TokenPattern();

    private Task<HttpResponseMessage> Send(HttpMethod method, string url, string token, object? body = null) => _api.SendAsync(method, url, body, token);

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json.Options))!;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode} {body}");
        Assert.Contains($"\"code\":\"{code}\"", body);
    }

    private async Task<string> SubjectAsync(string token) =>
        (await OkAsync<List<SubjectOption>>(await Send(HttpMethod.Get, "/api/classroom/subjects?program=LSI&level=1", token)))[0].Key;

    private async Task<CourseDetail> CourseAsync(TestSession teacher, params string[] classes)
    {
        var ids = (classes.Length == 0 ? [ClassA] : classes).Select(c => _classes[c]).ToList();
        return await OkAsync<CourseDetail>(await Send(HttpMethod.Post, "/api/classroom/courses", teacher.AccessToken,
            new CourseRequest("Électronique " + Guid.NewGuid().ToString("N")[..5], "Cours du S1.", await SubjectAsync(teacher.AccessToken), "LSI", 1, Semester.S1, ids)));
    }

    private static string Tunis(DateTimeOffset value) =>
        TimeZoneInfo.ConvertTime(value, ClassroomRules.Tunis).ToString("yyyy-MM-ddTHH:mm:ss");

    private static AssignmentRequest Homework(DateTimeOffset due, LatePolicy late = LatePolicy.AcceptesEnRetard, string title = "TP 1 : filtres",
        SubmissionMode mode = SubmissionMode.Individuel, GroupFormation? formation = null, DateTimeOffset? groupsLock = null, bool showAverage = false) =>
        new(title, "Rendre le **compte rendu**.", Tunis(due), 20, mode, mode == SubmissionMode.Groupe ? 2 : null, mode == SubmissionMode.Groupe ? 2 : null,
            formation, groupsLock is { } l ? Tunis(l) : null, late, showAverage, null);

    private async Task<AssignmentDetail> AssignmentAsync(TestSession teacher, Guid courseId, AssignmentRequest request) =>
        await OkAsync<AssignmentDetail>(await Send(HttpMethod.Post, $"/api/classroom/courses/{courseId}/assignments", teacher.AccessToken, request));

    private static byte[] Pdf(string marker) => Encoding.ASCII.GetBytes($"%PDF-1.4\n% {marker} {Guid.NewGuid()}\n1 0 obj << /Type /Page >> endobj\n%%EOF");

    private async Task NetworkUploadAsync(string url, string token)
    {
        using var bitmap = new SkiaSharp.SKBitmap(400, 300);
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            canvas.Clear(SkiaSharp.SKColors.Coral);
        }

        var png = SkiaSharp.SKImage.FromBitmap(bitmap).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "photo.png");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await factory.CreateClient().SendAsync(request);
        Assert.True(response.IsSuccessStatusCode, $"{url} : {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private async Task<HttpResponseMessage> UploadAsync(string token, Guid courseId, FilePurpose purpose, params (string Name, byte[] Content)[] files)
    {
        using var form = new MultipartFormDataContent();
        foreach (var (name, content) in files)
        {
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(part, "files", name);
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/classroom/courses/{courseId}/files?purpose={purpose}") { Content = form };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await factory.CreateClient().SendAsync(request);
    }

    private async Task<CourseFileDto> FileAsync(TestSession who, Guid courseId, string name = "rendu.pdf", byte[]? content = null, FilePurpose purpose = FilePurpose.Rendu) =>
        await OkAsync<CourseFileDto>(await UploadAsync(who.AccessToken, courseId, purpose, (name, content ?? Pdf(name))));

    private async Task<MySubmission> SubmitAsync(TestSession student, Guid courseId, Guid assignmentId, params Guid[] fileIds)
    {
        if (fileIds.Length == 0)
        {
            fileIds = [(await FileAsync(student, courseId)).Id];
        }

        return await OkAsync<MySubmission>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{assignmentId}/my-submission", student.AccessToken, new SubmitRequest(fileIds)));
    }

    private async Task<List<NotificationDto>> NotificationsAsync(TestSession s) =>
        [.. (await OkAsync<NotificationPage>(await Send(HttpMethod.Get, "/api/notifications", s.AccessToken))).Items];

    private async Task<NotificationDto> WaitForNotificationAsync(TestSession s, NotificationKind kind, Func<NotificationDto, bool>? where = null)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            var found = (await NotificationsAsync(s)).FirstOrDefault(n => n.Kind == kind && (where is null || where(n)));
            if (found is not null)
            {
                return found;
            }

            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"Notification {kind} attendue.");
            await Task.Delay(150);
        }
    }

    private async Task DrainAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        var watch = Stopwatch.StartNew();
        while (await db.Jobs.AnyAsync(j => (j.Status == JobStatus.EnAttente || j.Status == JobStatus.EnCours) && j.NotBefore <= DateTimeOffset.UtcNow && j.ScheduleKey == null))
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(60));
            await Task.Delay(150);
        }
    }

    private T Db<T>(Func<ClassroomDbContext, T> action)
    {
        using var scope = factory.Services.CreateScope();
        return action(scope.ServiceProvider.GetRequiredService<ClassroomDbContext>());
    }

    private async Task DbAsync(Func<ClassroomDbContext, Task> action)
    {
        using var scope = factory.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<ClassroomDbContext>());
    }

    // ======================= Pilote et accès =======================

    [Fact]
    public async Task Only_pilot_teachers_create_courses_and_the_admin_can_create_one_for_a_teacher()
    {
        var outsider = await TeacherAsync(pilot: false);
        var me = await OkAsync<ClassroomMe>(await Send(HttpMethod.Get, "/api/classroom/me", outsider.AccessToken));
        Assert.True(me.Enabled);
        Assert.False(me.ShowNav); // ni pilote ni cours : pas d'onglet « Cours »
        await AssertProblemAsync(await Send(HttpMethod.Post, "/api/classroom/courses", outsider.AccessToken,
            new CourseRequest("Cours", null, await SubjectAsync(outsider.AccessToken), "LSI", 1, Semester.S1, [_classes[ClassA]])), HttpStatusCode.Forbidden, "not_pilot");

        var byAdmin = await OkAsync<CourseDetail>(await Send(HttpMethod.Post, "/api/admin/classroom/courses", _admin,
            new AdminCourseRequest(outsider.User.Id, new CourseRequest("Physique 1", null, await SubjectAsync(_admin), "LSI", 1, Semester.S2, [_classes[ClassA]]))));
        Assert.Equal("Admin", byAdmin.Summary.MyRole);
        Assert.True((await OkAsync<ClassroomMe>(await Send(HttpMethod.Get, "/api/classroom/me", outsider.AccessToken))).ShowNav); // a un cours
        var mine = await OkAsync<CourseList>(await Send(HttpMethod.Get, "/api/classroom/courses", outsider.AccessToken));
        Assert.Contains(mine.Active, c => c.Id == byAdmin.Summary.Id && c.MyRole == "Proprietaire");

        var pilot = await TeacherAsync();
        Assert.True((await OkAsync<ClassroomMe>(await Send(HttpMethod.Get, "/api/classroom/me", pilot.AccessToken))).CanCreate);
        await AssertProblemAsync(await Send(HttpMethod.Post, "/api/classroom/courses", pilot.AccessToken,
            new CourseRequest("Cours", null, "matiere-inconnue", "LSI", 1, Semester.S1, [_classes[ClassA]])), HttpStatusCode.BadRequest, "unknown_subject");
    }

    [Fact]
    public async Task Students_of_the_classes_are_enrolled_and_the_tab_shows_only_for_them()
    {
        var teacher = await TeacherAsync();
        var inClass = await StudentAsync(ClassA);
        var elsewhere = await StudentAsync(ClassC);
        Assert.False((await OkAsync<ClassroomMe>(await Send(HttpMethod.Get, "/api/classroom/me", elsewhere.AccessToken))).ShowNav);
        var course = await CourseAsync(teacher, ClassA);

        Assert.True((await OkAsync<ClassroomMe>(await Send(HttpMethod.Get, "/api/classroom/me", inClass.AccessToken))).ShowNav);
        Assert.Contains((await OkAsync<CourseList>(await Send(HttpMethod.Get, "/api/classroom/courses", inClass.AccessToken))).Active, c => c.Id == course.Summary.Id);
        Assert.False((await OkAsync<ClassroomMe>(await Send(HttpMethod.Get, "/api/classroom/me", elsewhere.AccessToken))).ShowNav);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", elsewhere.AccessToken)).StatusCode);
        var people = await OkAsync<CoursePeople>(await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}/people", teacher.AccessToken));
        Assert.Contains(people.Students, s => s.UserId == inClass.User.Id);
        Assert.Null((await OkAsync<CourseDetail>(await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", inClass.AccessToken))).AccessCode);
    }

    [Fact]
    public async Task Exceptions_join_with_the_access_code_after_teacher_approval_and_removed_students_lose_access()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var repeater = await StudentAsync(ClassC);
        await AssertProblemAsync(await Send(HttpMethod.Post, "/api/classroom/join", repeater.AccessToken, new JoinCourseRequest("ZZZZZZZ")), HttpStatusCode.NotFound, "unknown_code");
        var join = await OkAsync<JoinCourseResult>(await Send(HttpMethod.Post, "/api/classroom/join", repeater.AccessToken, new JoinCourseRequest(course.AccessCode!.ToLowerInvariant())));
        Assert.Equal(MemberStatus.Demande, join.Status);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", repeater.AccessToken)).StatusCode);
        await WaitForNotificationAsync(teacher, NotificationKind.CourseJoinRequest);

        await OkAsync<CoursePeople>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/requests/{repeater.User.Id}/accept", teacher.AccessToken));
        Assert.Equal("Etudiant", (await OkAsync<CourseDetail>(await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", repeater.AccessToken))).Summary.MyRole);
        await WaitForNotificationAsync(repeater, NotificationKind.CourseAdded);

        var classmate = await StudentAsync();
        await OkAsync<CoursePeople>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/people/{classmate.User.Id}/remove", teacher.AccessToken));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}/posts", classmate.AccessToken)).StatusCode);
        await AssertProblemAsync(await Send(HttpMethod.Post, "/api/classroom/join", classmate.AccessToken, new JoinCourseRequest(course.AccessCode!)), HttpStatusCode.Forbidden, "removed_from_course");
        var people = await OkAsync<CoursePeople>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/people/{classmate.User.Id}/restore", teacher.AccessToken));
        Assert.Contains(people.Students, s => s.UserId == classmate.User.Id);
    }

    [Fact]
    public async Task A_removed_co_teacher_has_no_access_anymore()
    {
        var owner = await TeacherAsync();
        var co = await TeacherAsync(pilot: false);
        var course = await CourseAsync(owner);
        var student = await StudentAsync();
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/teachers", owner.AccessToken, new UserIdRequest(student.User.Id)),
            HttpStatusCode.BadRequest, "not_a_teacher");
        await OkAsync<CourseDetail>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/teachers", owner.AccessToken, new UserIdRequest(co.User.Id)));
        Assert.True((await OkAsync<CourseDetail>(await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", co.AccessToken))).CanEdit);
        var a = await AssignmentAsync(co, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(3)));

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/classroom/courses/{course.Summary.Id}/teachers/{co.User.Id}", owner.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", co.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/submissions", co.AccessToken)).StatusCode);
        await AssertProblemAsync(await Send(HttpMethod.Delete, $"/api/classroom/courses/{course.Summary.Id}/teachers/{owner.User.Id}", owner.AccessToken), HttpStatusCode.Conflict, "owner_stays");
    }

    // ======================= Date limite et statuts =======================

    [Fact]
    public async Task Late_submissions_are_refused_or_marked_late_and_statuses_follow_a_moved_deadline()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var student = await StudentAsync();
        var passed = DateTimeOffset.UtcNow.AddMinutes(-1);
        var refused = await AssignmentAsync(teacher, course.Summary.Id, Homework(passed, LatePolicy.Refuses, "Refusés"));
        var file = await FileAsync(student, course.Summary.Id);
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{refused.Summary.Id}/my-submission", student.AccessToken, new SubmitRequest([file.Id])),
            HttpStatusCode.Conflict, "deadline_passed");
        Assert.Equal(SubmissionStatus.NonRendu, (await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{refused.Summary.Id}/my-submission", student.AccessToken))).Status);

        var accepted = await AssignmentAsync(teacher, course.Summary.Id, Homework(passed, LatePolicy.AcceptesEnRetard, "Acceptés"));
        var late = await SubmitAsync(student, course.Summary.Id, accepted.Summary.Id, file.Id);
        Assert.Equal(SubmissionStatus.RenduEnRetard, late.Status);
        Assert.True(late.Versions[0].Late);

        // Rendu à l'heure, puis la date limite est avancée avant le rendu : le statut est recalculé.
        var later = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(2), LatePolicy.AcceptesEnRetard, "Avancé"));
        var onTime = await SubmitAsync(student, course.Summary.Id, later.Summary.Id);
        Assert.Equal(SubmissionStatus.Rendu, onTime.Status);
        await OkAsync<AssignmentDetail>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{later.Summary.Id}", teacher.AccessToken,
            Homework(DateTimeOffset.UtcNow.AddHours(-2), LatePolicy.AcceptesEnRetard, "Avancé")));
        var recomputed = await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{later.Summary.Id}/my-submission", student.AccessToken));
        Assert.Equal(SubmissionStatus.RenduEnRetard, recomputed.Status);
        var table = await OkAsync<SubmissionTable>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{later.Summary.Id}/submissions", teacher.AccessToken));
        Assert.Equal(SubmissionStatus.RenduEnRetard, table.Rows.Single(r => r.UserId == student.User.Id).Status);

        // Prolongation pour cet étudiant : de nouveau à l'heure.
        await OkAsync<SubmissionTable>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{later.Summary.Id}/extensions", teacher.AccessToken,
            new ExtensionRequest(student.User.Id, null, Tunis(DateTimeOffset.UtcNow.AddDays(1)))));
        Assert.Equal(SubmissionStatus.Rendu, (await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{later.Summary.Id}/my-submission", student.AccessToken))).Status);
        await WaitForNotificationAsync(student, NotificationKind.ExtensionGranted);
    }

    [Fact]
    public async Task The_receipt_lists_server_time_names_sizes_and_the_sha256_of_the_stored_files()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var student = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        var content = Pdf("compte rendu");
        var zip = new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00, 0x08, 0x00, 1, 2, 3, 4, 5 };
        var pdf = await FileAsync(student, course.Summary.Id, "compte-rendu.pdf", content);
        var project = await FileAsync(student, course.Summary.Id, "projet.zip", zip);
        Assert.Equal(FileKind.Zip, project.Kind);
        await AssertProblemAsync(await UploadAsync(student.AccessToken, course.Summary.Id, FilePurpose.Rendu, ("programme.zip", "MZ\u0090\0 exe"u8.ToArray())),
            HttpStatusCode.UnsupportedMediaType, "unsupported_file_type");

        var before = DateTimeOffset.UtcNow;
        var mine = await SubmitAsync(student, course.Summary.Id, a.Summary.Id, pdf.Id, project.Id);
        var v = Assert.Single(mine.Versions);
        Assert.InRange(v.SubmittedAt, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Equal(["compte-rendu.pdf", "projet.zip"], v.Files.Select(f => f.Name));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(content)), v.Files[0].Sha256);
        Assert.Equal(content.Length, v.Files[0].SizeBytes);
        // L'empreinte correspond bien au fichier stocké (le ZIP est stocké tel quel, jamais ouvert).
        foreach (var f in v.Files)
        {
            Assert.Contains(factory.Storage.Objects.Values, stored => Convert.ToHexStringLower(SHA256.HashData(stored)) == f.Sha256);
        }

        Assert.Contains(factory.Storage.Objects.Values, stored => stored.SequenceEqual(zip));
    }

    [Fact]
    public async Task Versions_keep_their_history_and_intermediate_files_are_dropped_30_days_after_the_deadline()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var student = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        var v1 = await SubmitAsync(student, course.Summary.Id, a.Summary.Id);
        var v2 = await SubmitAsync(student, course.Summary.Id, a.Summary.Id);
        var v3 = await SubmitAsync(student, course.Summary.Id, a.Summary.Id);
        Assert.Equal([3, 2, 1], v3.Versions.Select(v => v.Number));
        Assert.True(v3.Versions[0].Current);

        // Date limite il y a 31 jours : v1 et v2 à l'heure, v3 (courante) en retard.
        var due = DateTimeOffset.UtcNow.AddDays(-31);
        await DbAsync(async db =>
        {
            await db.Assignments.Where(x => x.Id == a.Summary.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.DueAt, due));
            var versions = await db.Versions.Where(x => x.SubmissionId == v3.SubmissionId).ToListAsync();
            foreach (var version in versions)
            {
                version.SubmittedAt = version.Number switch { 1 => due.AddDays(-2), 2 => due.AddDays(-1), _ => due.AddHours(1) };
            }

            await db.SaveChangesAsync();
        });
        await factory.Services.GetRequiredService<ClassroomWorker>().RetentionAsync(CancellationToken.None);

        var after = await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", student.AccessToken));
        Assert.Equal(3, after.Versions.Count); // métadonnées gardées pour toujours
        Assert.True(after.Versions.Single(v => v.Number == 3).Files.Single().Kept); // version courante
        Assert.True(after.Versions.Single(v => v.Number == 2).Files.Single().Kept); // dernière version à l'heure
        var dropped = after.Versions.Single(v => v.Number == 1).Files.Single();
        Assert.False(dropped.Kept);
        Assert.Equal(v1.Versions[0].Files[0].Sha256, dropped.Sha256);
        await AssertProblemAsync(await Send(HttpMethod.Get, $"/api/classroom/files/{dropped.Id}/url?download=true", student.AccessToken), HttpStatusCode.Gone, "file_not_kept");
        Assert.Equal(v2.Versions[0].Files[0].Sha256, after.Versions.Single(v => v.Number == 2).Files.Single().Sha256);
    }

    [Fact]
    public async Task A_version_is_limited_to_10_files_and_50_MB()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var student = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        var many = new List<Guid>();
        for (var i = 0; i < 11; i++)
        {
            many.Add((await FileAsync(student, course.Summary.Id, $"page{i}.pdf")).Id);
        }

        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", student.AccessToken, new SubmitRequest(many)),
            HttpStatusCode.BadRequest, "too_many_files");

        var big = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            var bytes = new byte[18 * 1024 * 1024];
            Encoding.ASCII.GetBytes("%PDF-1.4\n").CopyTo(bytes, 0);
            bytes[^1] = (byte)i;
            big.Add((await FileAsync(student, course.Summary.Id, $"gros{i}.pdf", bytes)).Id);
        }

        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", student.AccessToken, new SubmitRequest(big)),
            HttpStatusCode.RequestEntityTooLarge, "submission_too_large");
    }

    // ======================= Confidentialité =======================

    [Fact]
    public async Task A_student_never_reads_another_submission_or_grade_even_by_url()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var alice = await StudentAsync();
        var bob = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        var aliceSubmission = await SubmitAsync(alice, course.Summary.Id, a.Summary.Id);
        var aliceFile = aliceSubmission.Versions[0].Files[0].Id;

        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/submissions/{aliceSubmission.SubmissionId}", bob.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/files/{aliceFile}/url?download=true", bob.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/submissions", bob.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}/grades.csv", bob.AccessToken)).StatusCode);
        Assert.Empty((await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", bob.AccessToken))).Versions);
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", bob.AccessToken, new SubmitRequest([aliceFile])),
            HttpStatusCode.BadRequest, "invalid_files");

        // Notes : brouillon invisible, puis seulement la sienne ; jamais de moyenne sans l'accord de l'enseignant.
        await OkAsync<SubmissionTable>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{alice.User.Id}", teacher.AccessToken, new GradeRequest(16.5m, "Bien")));
        await OkAsync<SubmissionTable>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{bob.User.Id}", teacher.AccessToken, new GradeRequest(9, null)));
        Assert.Null((await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", alice.AccessToken))).Grade);
        await AssertProblemAsync(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{alice.User.Id}", teacher.AccessToken, new GradeRequest(21, null)),
            HttpStatusCode.BadRequest, "invalid_points");

        var published = await OkAsync<PublishResult>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/grades/publish", teacher.AccessToken, new PublishGradesRequest([alice.User.Id])));
        Assert.Equal(1, published.Published);
        var aliceView = await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", alice.AccessToken));
        Assert.Equal(16.5m, aliceView.Grade!.Points);
        Assert.Equal(SubmissionStatus.Note, aliceView.Status);
        Assert.Null(aliceView.Grade.Average);
        Assert.Null((await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", bob.AccessToken))).Grade);
        await WaitForNotificationAsync(alice, NotificationKind.GradePublished);
        // Note publiée : le rendu est clos.
        Assert.False(aliceView.CanSubmit);
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", alice.AccessToken,
            new SubmitRequest([(await FileAsync(alice, course.Summary.Id)).Id])), HttpStatusCode.Conflict, "already_graded");

        // L'enseignant rouvre le rendu : la note repasse en brouillon (invisible), Alice est prévenue et peut redéposer.
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/reopen", bob.AccessToken, new ReopenRequest(alice.User.Id, null))).StatusCode);
        var reopened = await OkAsync<SubmissionTable>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/reopen", teacher.AccessToken, new ReopenRequest(alice.User.Id, null)));
        Assert.Equal(GradeStatus.Brouillon, reopened.Rows.Single(r => r.UserId == alice.User.Id).Grades.Single().Status);
        var open = await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", alice.AccessToken));
        Assert.True(open.CanSubmit);
        Assert.Null(open.Grade);
        Assert.Equal(SubmissionStatus.Rendu, open.Status);
        Assert.Contains("a rouvert ton rendu", (await WaitForNotificationAsync(alice, NotificationKind.SubmissionReopened)).Text);
        Assert.Equal(2, (await SubmitAsync(alice, course.Summary.Id, a.Summary.Id)).Versions.Count);
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/reopen", teacher.AccessToken, new ReopenRequest(alice.User.Id, null)),
            HttpStatusCode.Conflict, "not_graded");
        var raw = await (await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", alice.AccessToken)).Content.ReadAsStringAsync();
        Assert.DoesNotContain(bob.User.Id.ToString(), raw);
    }

    [Fact]
    public async Task The_average_is_shown_only_if_the_teacher_wants_it_and_with_at_least_5_grades()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var students = new List<TestSession>();
        for (var i = 0; i < 5; i++)
        {
            students.Add(await StudentAsync());
        }

        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1), showAverage: true));
        var points = new[] { 10m, 12m, 14m, 16m, 13m };
        for (var i = 0; i < 4; i++)
        {
            await OkAsync<SubmissionTable>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{students[i].User.Id}", teacher.AccessToken, new GradeRequest(points[i], null)));
        }

        await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/grades/publish", teacher.AccessToken, new PublishGradesRequest(null));
        Assert.Null((await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", students[0].AccessToken))).Grade!.Average);
        await OkAsync<SubmissionTable>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{students[4].User.Id}", teacher.AccessToken, new GradeRequest(points[4], null)));
        await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/grades/publish", teacher.AccessToken, new PublishGradesRequest(null));
        Assert.Equal(13m, (await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", students[0].AccessToken))).Grade!.Average);
    }

    // ======================= Changement de classe, archivage =======================

    [Fact]
    public async Task Changing_class_moves_the_student_to_the_new_courses_and_keeps_old_submissions_and_grades()
    {
        var teacher = await TeacherAsync();
        var oldCourse = await CourseAsync(teacher, ClassA);
        var newCourse = await CourseAsync(teacher, ClassB);
        var student = await StudentAsync(ClassA);
        var a = await AssignmentAsync(teacher, oldCourse.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        await SubmitAsync(student, oldCourse.Summary.Id, a.Summary.Id);
        await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{student.User.Id}", teacher.AccessToken, new GradeRequest(14, "Correct"));
        await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/grades/publish", teacher.AccessToken, new PublishGradesRequest(null));

        var change = await _api.SendAsync(HttpMethod.Put, "/api/me/group", new ChangeGroupRequest(_classes[ClassB]), student.AccessToken);
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
        await ApiDriver.UpdateSessionAsync(student, change);

        var list = await OkAsync<CourseList>(await Send(HttpMethod.Get, "/api/classroom/courses", student.AccessToken));
        Assert.Contains(list.Active, c => c.Id == newCourse.Summary.Id);
        Assert.DoesNotContain(list.Active, c => c.Id == oldCourse.Summary.Id);
        Assert.Contains(list.Former, c => c.Id == oldCourse.Summary.Id && c.MyRole == "Ancien");

        // Ancien cours : ses rendus et sa note en lecture seule, ni flux ni supports, aucun nouveau rendu.
        var old = await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", student.AccessToken));
        Assert.Equal(14m, old.Grade!.Points);
        Assert.Single(old.Versions);
        Assert.True(old.ReadOnly);
        Assert.False(old.CanSubmit);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/courses/{oldCourse.Summary.Id}/posts", student.AccessToken)).StatusCode);
        var file = await UploadAsync(student.AccessToken, oldCourse.Summary.Id, FilePurpose.Rendu, ("x.pdf", Pdf("x")));
        Assert.Equal(HttpStatusCode.Forbidden, file.StatusCode);

        // Côté enseignant, le rendu et la note restent, marqués « a quitté le cours ».
        var table = await OkAsync<SubmissionTable>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/submissions", teacher.AccessToken));
        var row = table.Rows.Single(r => r.UserId == student.User.Id);
        Assert.True(row.LeftCourse);
        Assert.Equal(14m, row.Grades.Single().Points);
    }

    [Fact]
    public async Task An_archived_course_is_read_only_and_only_the_owner_or_the_admin_unarchives_it()
    {
        var teacher = await TeacherAsync();
        var co = await TeacherAsync(pilot: false);
        var course = await CourseAsync(teacher);
        await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/teachers", teacher.AccessToken, new UserIdRequest(co.User.Id));
        var student = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        var file = await FileAsync(student, course.Summary.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/archive", co.AccessToken)).StatusCode);
        var archived = await OkAsync<CourseDetail>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/archive", teacher.AccessToken));
        Assert.Equal(CourseStatus.Archive, archived.Summary.Status);

        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", student.AccessToken, new SubmitRequest([file.Id])),
            HttpStatusCode.Conflict, "course_archived");
        await AssertProblemAsync(await UploadAsync(student.AccessToken, course.Summary.Id, FilePurpose.Rendu, ("y.pdf", Pdf("y"))), HttpStatusCode.Conflict, "course_archived");
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/posts", teacher.AccessToken, new CoursePostRequest("Bonjour")),
            HttpStatusCode.Conflict, "course_archived");
        Assert.Contains((await OkAsync<CourseList>(await Send(HttpMethod.Get, "/api/classroom/courses", student.AccessToken))).Archived, c => c.Id == course.Summary.Id);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}/posts", student.AccessToken)).StatusCode);

        Assert.Equal(CourseStatus.Actif, (await OkAsync<CourseDetail>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/unarchive", _admin))).Summary.Status);
        await SubmitAsync(student, course.Summary.Id, a.Summary.Id, file.Id);
    }

    // ======================= Groupes =======================

    [Fact]
    public async Task Pairs_formed_by_students_submit_once_and_the_group_submission_stays_when_a_member_leaves()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var s1 = await StudentAsync();
        var s2 = await StudentAsync();
        var s3 = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(3), mode: SubmissionMode.Groupe,
            formation: GroupFormation.Etudiants, groupsLock: DateTimeOffset.UtcNow.AddDays(1), title: "Projet en binôme"));

        // Sans groupe, avant le verrouillage : pas de rendu possible.
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", s1.AccessToken,
            new SubmitRequest([(await FileAsync(s1, course.Summary.Id)).Id])), HttpStatusCode.Conflict, "no_group");

        var view = await OkAsync<GroupsView>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups", s1.AccessToken, new CreateGroupRequest("Les filtres", null)));
        var group = view.Groups.Single(g => g.Mine);
        await OkAsync<GroupsView>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups/{group.Id}/invite", s1.AccessToken, new GroupMembersRequest([s2.User.Id])));
        var invited = await OkAsync<GroupsView>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/groups", s2.AccessToken));
        Assert.Single(invited.MyInvitations);
        await OkAsync<GroupsView>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups/{group.Id}/accept", s2.AccessToken));
        // Binôme complet : un troisième ne peut pas entrer.
        await OkAsync<GroupsView>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups/{group.Id}/invite", s1.AccessToken, new GroupMembersRequest([s3.User.Id])));
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups/{group.Id}/accept", s3.AccessToken), HttpStatusCode.Conflict, "group_full");

        var submitted = await SubmitAsync(s2, course.Summary.Id, a.Summary.Id);
        Assert.Equal(SubmissionStatus.Rendu, submitted.Status);
        var forS1 = await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", s1.AccessToken));
        Assert.Equal(submitted.SubmissionId, forS1.SubmissionId); // un seul rendu pour le groupe
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups/{group.Id}/leave", s1.AccessToken),
            HttpStatusCode.Conflict, "group_has_submission");

        // Note de groupe copiée, puis ajustée pour un membre.
        await OkAsync<SubmissionTable>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/groups/{group.Id}/grade", teacher.AccessToken, new GradeRequest(15, "Bon travail")));
        var table = await OkAsync<SubmissionTable>(await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{s2.User.Id}", teacher.AccessToken, new GradeRequest(16, "Bon travail")));
        var row = table.Rows.Single(r => r.GroupId == group.Id);
        Assert.Equal([15m, 16m], row.Grades.OrderBy(g => g.Points).Select(g => g.Points!.Value));

        // Un membre quitte le cours : le rendu du groupe reste, pour l'autre membre comme pour l'enseignant.
        await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/people/{s2.User.Id}/remove", teacher.AccessToken);
        var after = await OkAsync<SubmissionTable>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/submissions", teacher.AccessToken));
        var groupRow = after.Rows.Single(r => r.GroupId == group.Id);
        Assert.Equal(1, groupRow.VersionCount);
        Assert.Contains(groupRow.Grades, g => g.UserId == s2.User.Id && g.LeftCourse);
        Assert.Single((await OkAsync<MySubmission>(await Send(HttpMethod.Get, $"/api/classroom/assignments/{a.Summary.Id}/my-submission", s1.AccessToken))).Versions);
    }

    [Fact]
    public async Task At_the_lock_date_teachers_get_the_list_of_students_without_a_group()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher, ClassB);
        var alone = await StudentAsync(ClassB, "Seulement");
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(3), mode: SubmissionMode.Groupe,
            formation: GroupFormation.Etudiants, groupsLock: DateTimeOffset.UtcNow.AddDays(1), title: "Projet verrouillé"));
        await DbAsync(db => db.Assignments.Where(x => x.Id == a.Summary.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.GroupsLockAt, DateTimeOffset.UtcNow.AddMinutes(-1))));
        await factory.Services.GetRequiredService<ClassroomWorker>().GroupsLockAsync(CancellationToken.None);
        var n = await WaitForNotificationAsync(teacher, NotificationKind.CourseGroupsLocked);
        Assert.Contains("Seulement", n.Text);
        await AssertProblemAsync(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/groups", alone.AccessToken, new CreateGroupRequest(null, null)),
            HttpStatusCode.Conflict, "groups_locked");
        // Après le verrouillage, sans groupe, l'étudiant rend seul.
        Assert.Equal(SubmissionStatus.Rendu, (await SubmitAsync(alone, course.Summary.Id, a.Summary.Id)).Status);
    }

    // ======================= Export, notifications, stockage =======================

    [Fact]
    public async Task Grades_export_to_a_csv_with_BOM_and_neutralised_formulas()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var student = await StudentAsync(lastName: "Hédi");
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1), title: "=SOMME(A1:A9)"));
        await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(2), title: "@cmd devoir"));
        await SubmitAsync(student, course.Summary.Id, a.Summary.Id);
        await Send(HttpMethod.Put, $"/api/classroom/assignments/{a.Summary.Id}/grades/{student.User.Id}", teacher.AccessToken, new GradeRequest(12.5m, null));

        var response = await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}/grades.csv", teacher.AccessToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        var text = Encoding.UTF8.GetString(bytes[3..]);
        Assert.Contains("'=SOMME(A1:A9) (/20)", text);
        Assert.Contains("'@cmd devoir (/20)", text);
        Assert.DoesNotContain(";=SOMME", text);
        Assert.Contains("HÉDI Sami", text);
        Assert.Contains("12,5", text);
        Assert.Contains("(note en brouillon)", text);
    }

    [Fact]
    public async Task All_submissions_are_zipped_in_the_background()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var s1 = await StudentAsync();
        var s2 = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        await SubmitAsync(s1, course.Summary.Id, a.Summary.Id);
        await SubmitAsync(s2, course.Summary.Id, a.Summary.Id);
        var job = await OkAsync<ExportDto>(await Send(HttpMethod.Post, $"/api/classroom/assignments/{a.Summary.Id}/export", teacher.AccessToken));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Get, $"/api/classroom/exports/{job.Id}", s1.AccessToken)).StatusCode);
        var watch = Stopwatch.StartNew();
        ExportDto ready;
        do
        {
            await factory.Services.GetRequiredService<ClassroomWorker>().ProcessExportAsync(CancellationToken.None);
            ready = await OkAsync<ExportDto>(await Send(HttpMethod.Get, $"/api/classroom/exports/{job.Id}", teacher.AccessToken));
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20));
        }
        while (ready.Status is ExportStatus.EnAttente or ExportStatus.EnCours);

        Assert.Equal(ExportStatus.Pret, ready.Status);
        Assert.Equal(2, ready.FileCount);
        Assert.NotNull(ready.Url);
    }

    [Fact]
    public async Task Course_notifications_and_the_reminder_only_for_students_who_have_not_submitted()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher, ClassB);
        var done = await StudentAsync(ClassB);
        var pending = await StudentAsync(ClassB);
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(3), title: "Rapport de stage"));
        Assert.Contains("Rapport de stage", (await WaitForNotificationAsync(pending, NotificationKind.AssignmentNew)).Text);

        var key = $"areminder:{a.Summary.Id:N}";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
            var job = await db.Jobs.AsNoTracking().SingleAsync(j => j.ScheduleKey == key);
            Assert.Equal(a.Summary.DueAt.AddHours(-24).ToUnixTimeSeconds(), job.NotBefore.ToUnixTimeSeconds());
            await SubmitAsync(done, course.Summary.Id, a.Summary.Id);
            await db.Jobs.Where(j => j.ScheduleKey == key).ExecuteUpdateAsync(s => s.SetProperty(j => j.NotBefore, DateTimeOffset.UtcNow.AddSeconds(-1)));
        }

        factory.Services.GetRequiredService<JobSignal>().Notify();
        Assert.Contains("Rapport de stage", (await WaitForNotificationAsync(pending, NotificationKind.AssignmentReminder)).Text);
        await DrainAsync();
        Assert.DoesNotContain(await NotificationsAsync(done), n => n.Kind == NotificationKind.AssignmentReminder);

        // Supports et flux : notifiés dans l'appli (catégorie « contenu »).
        var chapters = await OkAsync<List<ChapterDto>>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/chapters", teacher.AccessToken, new ChapterRequest("Chapitre 1")));
        var file = await FileAsync(teacher, course.Summary.Id, "cours.pdf", purpose: FilePurpose.Support);
        await OkAsync<List<ChapterDto>>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/materials", teacher.AccessToken,
            new MaterialRequest(chapters[0].Id, MaterialKind.Fichier, "Diodes", null, null, file.Id)));
        Assert.Equal(NotificationCategory.CoursContenu, (await WaitForNotificationAsync(pending, NotificationKind.CourseMaterial)).Category);
    }

    [Fact]
    public async Task Storage_is_counted_per_course_and_the_admin_is_alerted_at_80_percent()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var student = await StudentAsync();
        var a = await AssignmentAsync(teacher, course.Summary.Id, Homework(DateTimeOffset.UtcNow.AddDays(1)));
        await SubmitAsync(student, course.Summary.Id, a.Summary.Id);
        var detail = await OkAsync<CourseDetail>(await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", teacher.AccessToken));
        Assert.True(detail.StorageBytes > 0);
        Assert.Null((await OkAsync<CourseDetail>(await Send(HttpMethod.Get, $"/api/classroom/courses/{course.Summary.Id}", student.AccessToken))).StorageBytes);

        var report = await OkAsync<StorageReport>(await Send(HttpMethod.Get, "/api/admin/storage", _admin));
        Assert.Contains(report.Areas, x => x.Area == "Cours (supports et rendus)" && x.Bytes > 0);
        Assert.Contains(report.Areas, x => x.Area == "Ressources");
        Assert.Contains(report.Courses, c => c.CourseId == course.Summary.Id && c.Bytes == detail.StorageBytes);

        Assert.True(await factory.Services.GetRequiredService<ClassroomWorker>().StorageAlertAsync(CancellationToken.None, force: true, quotaBytes: 1));
        var admin = await _api.LoginAdminAsync();
        Assert.StartsWith("Stockage :", (await WaitForNotificationAsync(admin, NotificationKind.StorageAlert)).Text);

        // Tout est compté : photos des publications du réseau, photo de profil, bannière (tailles enregistrées à l'envoi).
        await NetworkUploadAsync("/api/me/profile/avatar", student.AccessToken);
        await NetworkUploadAsync("/api/me/profile/banner", student.AccessToken);
        await NetworkUploadAsync("/api/network/posts/images", student.AccessToken);
        long NetworkObjects() => factory.Storage.Objects.Where(o => o.Key.StartsWith("network/", StringComparison.Ordinal)).Sum(o => (long)o.Value.Length);
        long NetworkArea(StorageReport r) => r.Areas.Single(x => x.Area == "Réseau (photos, avatars, bannières)").Bytes;
        var withNetwork = await OkAsync<StorageReport>(await Send(HttpMethod.Get, "/api/admin/storage", _admin));
        Assert.True(NetworkObjects() > 0);
        Assert.Equal(NetworkObjects(), NetworkArea(withNetwork));

        // Rattrapage des fichiers envoyés avant l'enregistrement des tailles : relues dans le stockage.
        using (var scope = factory.Services.CreateScope())
        {
            var network = scope.ServiceProvider.GetRequiredService<FsmHub.Modules.Network.Infrastructure.NetworkDbContext>();
            await network.Images.ExecuteUpdateAsync(x => x.SetProperty(i => i.SizeBytes, (long?)null));
            await network.Profiles.ExecuteUpdateAsync(x => x.SetProperty(p => p.AvatarBytes, (long?)null).SetProperty(p => p.BannerBytes, (long?)null));
        }

        Assert.Equal(0, NetworkArea(await OkAsync<StorageReport>(await Send(HttpMethod.Get, "/api/admin/storage", _admin))));
        Assert.True(await factory.Services.GetRequiredService<FsmHub.Modules.Network.Infrastructure.NetworkStorageBackfill>().RunAsync(CancellationToken.None) >= 3);
        Assert.Equal(NetworkObjects(), NetworkArea(await OkAsync<StorageReport>(await Send(HttpMethod.Get, "/api/admin/storage", _admin))));
        Assert.Contains((await OkAsync<StorageReport>(await Send(HttpMethod.Get, "/api/admin/storage", _admin))).Areas, x => x.Area == "Pièces jointes des annonces");

        // Plafond de 2 Go par cours : au-delà, refus.
        await DbAsync(db => db.Courses.Where(c => c.Id == course.Summary.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.StorageBytes, ClassroomRules.CourseQuotaBytes - 10)));
        await AssertProblemAsync(await UploadAsync(student.AccessToken, course.Summary.Id, FilePurpose.Rendu, ("z.pdf", Pdf("z"))), HttpStatusCode.RequestEntityTooLarge, "course_storage_full");
    }

    [Fact]
    public async Task Course_feed_comments_go_through_the_interactions_engine()
    {
        var teacher = await TeacherAsync();
        var course = await CourseAsync(teacher);
        var author = await StudentAsync();
        var outsider = await StudentAsync(ClassC);
        var post = await OkAsync<CoursePostDto>(await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/posts", teacher.AccessToken, new CoursePostRequest("TP déplacé en salle 102.")));
        var student = await StudentAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/classroom/courses/{course.Summary.Id}/posts", student.AccessToken, new CoursePostRequest("Spam"))).StatusCode);
        var content = new FsmHub.Modules.Interactions.Contracts.ContentRef("Classroom", "Post", post.Id);

        // Un étudiant d'une autre classe : le contenu est absent (interdit) ; il ne peut pas commenter.
        Assert.Empty(await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", outsider.AccessToken, new ThreadsRequest([content]))));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Post, "/api/interactions/comments", outsider.AccessToken, new NewCommentRequest(content, "Bonjour", null))).StatusCode);

        var thread = await OkAsync<InteractionThread>(await Send(HttpMethod.Post, "/api/interactions/comments", author.AccessToken, new NewCommentRequest(content, "Merci !", null)));
        var comment = thread.Comments.Single();
        await WaitForNotificationAsync(teacher, NotificationKind.CoursePostCommented);
        await OkAsync<InteractionThread>(await Send(HttpMethod.Post, "/api/interactions/comments", teacher.AccessToken, new NewCommentRequest(content, "Avec plaisir", comment.Id)));
        for (var i = 0; i < ModerationRules.ReportsToHide; i++)
        {
            var reporter = await StudentAsync();
            Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{comment.Id}/reports", reporter.AccessToken, new InteractionReportRequest(ReportReason.Inapproprie, null))).StatusCode);
        }

        var forStudent = (await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", student.AccessToken, new ThreadsRequest([content])))).Single();
        var hidden = forStudent.Comments.Single(c => c.Id == comment.Id);
        Assert.Equal(InteractionCommentStatus.Masque, hidden.Status);
        Assert.Null(hidden.Body);
        Assert.Equal(1, forStudent.Count); // seule la réponse reste visible
        var queue = await OkAsync<List<CommentQueueItem>>(await Send(HttpMethod.Get, "/api/interactions/comments/queue?module=Classroom", teacher.AccessToken));
        Assert.Contains(queue, q => q.Comment.Id == comment.Id && q.Comment.Body == "Merci !");
        Assert.Empty(await OkAsync<List<CommentQueueItem>>(await Send(HttpMethod.Get, "/api/interactions/comments/queue?module=Classroom", student.AccessToken)));
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Post, $"/api/interactions/comments/{comment.Id}/moderation/restore", student.AccessToken, new CommentDecisionRequest(null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Post, $"/api/interactions/comments/{comment.Id}/moderation/restore", teacher.AccessToken, new CommentDecisionRequest(null, "Rien de grave"))).StatusCode);
        Assert.Equal(InteractionCommentStatus.Visible, (await OkAsync<List<InteractionThread>>(await Send(HttpMethod.Post, "/api/interactions/threads", student.AccessToken, new ThreadsRequest([content])))).Single().Comments.Single(c => c.Id == comment.Id).Status);

        // Limite commune : 30 commentaires par heure et par module (le Classroom n'en avait pas).
        for (var i = 1; i < InteractionRules.CommentsPerHour; i++)
        {
            await OkAsync<InteractionThread>(await Send(HttpMethod.Post, "/api/interactions/comments", author.AccessToken, new NewCommentRequest(content, $"Message {i}", null)));
        }

        var tooMany = await Send(HttpMethod.Post, "/api/interactions/comments", author.AccessToken, new NewCommentRequest(content, "Un de trop", null));
        await AssertProblemAsync(tooMany, HttpStatusCode.TooManyRequests, "comment_rate_limited");
    }
}

/// <summary>Feature flag désactivé (RoomOccupancyApiFactory : CLASSROOM_ENABLED à false).</summary>
[Collection(RoomOccupancyCollection.Name)]
public sealed class ClassroomDisabledTests(RoomOccupancyApiFactory factory)
{
    [Fact]
    public async Task Every_route_answers_feature_disabled_and_the_tab_is_hidden()
    {
        var api = new ApiDriver(factory);
        var admin = await api.LoginAdminAsync();
        var courses = await api.SendAsync(HttpMethod.Get, "/api/classroom/courses", accessToken: admin.AccessToken);
        Assert.Equal(HttpStatusCode.NotFound, courses.StatusCode);
        Assert.Contains("feature_disabled", await courses.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(HttpMethod.Get, "/api/admin/classroom/pilots", accessToken: admin.AccessToken)).StatusCode);
        var me = (await (await api.SendAsync(HttpMethod.Get, "/api/classroom/me", accessToken: admin.AccessToken)).Content.ReadFromJsonAsync<ClassroomMe>(Json.Options))!;
        Assert.False(me.Enabled);
        Assert.False(me.ShowNav);
    }
}
