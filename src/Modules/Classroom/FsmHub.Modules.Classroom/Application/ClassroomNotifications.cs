using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Notifications.Contracts;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>Événements du Classroom envoyés au module Notifications (jamais bloquant : INotifier ne lève pas).</summary>
internal static class ClassroomNotifications
{
    public const string Module = "Classroom";

    public static string CoursePath(Guid courseId) => $"/cours/{courseId}";

    public static string AssignmentPath(Guid courseId, Guid assignmentId) => $"/cours/{courseId}/devoirs/{assignmentId}";

    private static NotificationSource CourseSource(Guid id) => new(Module, "Course", id.ToString());

    private static NotificationSource AssignmentSource(Guid id) => new(Module, "Assignment", id.ToString());

    private static Dictionary<string, string> Params(Course c, string? title = null, DateTimeOffset? due = null)
    {
        var p = new Dictionary<string, string> { ["course"] = c.Title };
        if (title is not null)
        {
            p["title"] = title.Length > 80 ? title[..80] + "…" : title;
        }

        if (due is { } d)
        {
            p["due"] = ClassroomRules.FormatTunis(d);
        }

        return p;
    }

    public static async Task AssignmentCreatedAsync(INotifier n, Course c, Assignment a, Guid actorId, DateTimeOffset now, CancellationToken ct)
    {
        await n.PublishAsync(new NotificationEvent(NotificationKind.AssignmentNew, Audience.Of(AudienceKind.CourseStudents, c.Id), actorId,
            AssignmentSource(a.Id), AssignmentPath(c.Id, a.Id), $"anew:{a.Id:N}", Params(c, a.Title, a.DueAt)), ct);
        await ScheduleReminderAsync(n, c, a, now, ct);
    }

    /// <summary>Rappel 24 h avant la date limite, aux inscrits qui n'ont encore rien rendu (évalué au moment de l'envoi).</summary>
    public static Task ScheduleReminderAsync(INotifier n, Course c, Assignment a, DateTimeOffset now, CancellationToken ct) =>
        ScheduleAsync(n, $"areminder:{a.Id:N}", a.Id, c, a, a.DueAt, now, ct);

    /// <summary>Prolongation : rappel propre à l'étudiant ou au groupe (audience résolue à partir de la prolongation).</summary>
    public static Task ScheduleExtensionReminderAsync(INotifier n, Course c, Assignment a, Extension e, DateTimeOffset now, CancellationToken ct) =>
        ScheduleAsync(n, $"areminder:{a.Id:N}:{e.Id:N}", e.Id, c, a, e.DueAt, now, ct);

    private static Task ScheduleAsync(INotifier n, string key, Guid audienceId, Course c, Assignment a, DateTimeOffset due, DateTimeOffset now, CancellationToken ct)
    {
        var at = due - ClassroomRules.ReminderBefore;
        if (at <= now || a.Deleted || c.Status == CourseStatus.Archive)
        {
            return n.CancelAsync(key, ct);
        }

        return n.ScheduleAsync(key, at, new NotificationEvent(NotificationKind.AssignmentReminder, Audience.Of(AudienceKind.AssignmentPending, audienceId),
            null, AssignmentSource(a.Id), AssignmentPath(c.Id, a.Id), $"areminder:{a.Id:N}", Params(c, a.Title, due)), ct);
    }

    public static async Task CancelRemindersAsync(INotifier n, Assignment a, IEnumerable<Guid> extensionIds, CancellationToken ct)
    {
        await n.CancelAsync($"areminder:{a.Id:N}", ct);
        foreach (var id in extensionIds)
        {
            await n.CancelAsync($"areminder:{a.Id:N}:{id:N}", ct);
        }
    }

    public static Task GradePublishedAsync(INotifier n, Course c, Assignment a, Guid studentId, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.GradePublished, Audience.User(studentId), actorId,
            AssignmentSource(a.Id), AssignmentPath(c.Id, a.Id), $"grade:{a.Id:N}", Params(c, a.Title)), ct);

    public static Task SubmissionCommentAsync(INotifier n, Course c, Assignment a, Guid studentId, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.SubmissionComment, Audience.User(studentId), actorId,
            AssignmentSource(a.Id), AssignmentPath(c.Id, a.Id), $"gcomment:{a.Id:N}", Params(c, a.Title)), ct);

    public static Task SubmissionReopenedAsync(INotifier n, Course c, Assignment a, IReadOnlyList<Guid> studentIds, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.SubmissionReopened, Audience.Users(studentIds), actorId,
            AssignmentSource(a.Id), AssignmentPath(c.Id, a.Id), $"reopen:{a.Id:N}", Params(c, a.Title)), ct);

    public static Task ExtensionGrantedAsync(INotifier n, Course c, Assignment a, IReadOnlyList<Guid> studentIds, DateTimeOffset due, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.ExtensionGranted, Audience.Users(studentIds), actorId,
            AssignmentSource(a.Id), AssignmentPath(c.Id, a.Id), $"ext:{a.Id:N}", Params(c, a.Title, due)), ct);

    public static Task MaterialAsync(INotifier n, Course c, Material m, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.CourseMaterial, Audience.Of(AudienceKind.CourseStudents, c.Id), actorId,
            CourseSource(c.Id), $"{CoursePath(c.Id)}?onglet=supports", $"material:{m.Id:N}", Params(c, m.Title)), ct);

    public static Task PostAsync(INotifier n, Course c, CoursePost p, CancellationToken ct)
    {
        var parameters = Params(c);
        var excerpt = p.Body.ReplaceLineEndings(" ").Trim();
        parameters["excerpt"] = excerpt.Length > 80 ? excerpt[..80] + "…" : excerpt;
        return n.PublishAsync(new NotificationEvent(NotificationKind.CoursePost, Audience.Of(AudienceKind.CourseStudents, c.Id), p.AuthorId,
            new NotificationSource(Module, "Post", p.Id.ToString()), $"{CoursePath(c.Id)}#post-{p.Id}", $"cpost-course:{p.Id:N}", parameters), ct);
    }

    public static Task PostCommentedAsync(INotifier n, Course c, CoursePost p, Guid actorId, Guid recipientId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.CoursePostCommented, Audience.User(recipientId), actorId,
            new NotificationSource(Module, "Post", p.Id.ToString()), $"{CoursePath(c.Id)}#post-{p.Id}", $"ccomment-course:{p.Id:N}", Params(c)), ct);

    public static Task JoinRequestAsync(INotifier n, Course c, IReadOnlyList<Guid> teacherIds, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.CourseJoinRequest, Audience.Users(teacherIds), actorId,
            CourseSource(c.Id), $"{CoursePath(c.Id)}?onglet=participants", $"cjoin:{c.Id:N}", Params(c)), ct);

    public static Task CourseAddedAsync(INotifier n, Course c, Guid studentId, Guid actorId, CancellationToken ct) =>
        n.PublishAsync(new NotificationEvent(NotificationKind.CourseAdded, Audience.User(studentId), actorId,
            CourseSource(c.Id), CoursePath(c.Id), $"cadded:{c.Id:N}", Params(c)), ct);

    public static Task GroupsLockedAsync(INotifier n, Course c, Assignment a, IReadOnlyList<Guid> teacherIds, IReadOnlyList<string> withoutGroup, CancellationToken ct)
    {
        var p = Params(c, a.Title);
        p["count"] = withoutGroup.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var names = string.Join(", ", withoutGroup.Take(10));
        p["names"] = withoutGroup.Count > 10 ? $"{names}…" : names;
        return n.PublishAsync(new NotificationEvent(NotificationKind.CourseGroupsLocked, Audience.Users(teacherIds), null,
            AssignmentSource(a.Id), $"{AssignmentPath(c.Id, a.Id)}?onglet=groupes", $"glock:{a.Id:N}", p), ct);
    }
}
