using FsmHub.Modules.Classroom.Application;
using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Classroom.Infrastructure;

/// <summary>
/// Droits du Classroom pour le moteur d'interactions (commentaires des annonces du flux d'un cours) :
/// voir et commenter = inscrits et enseignants du cours (cours actif pour commenter) ; modérer = enseignants.
/// </summary>
internal sealed class ClassroomInteractions(ClassroomDbContext db, ClassroomAccess access, INotifier notifier) : IInteractionModule
{
    public const string PostType = "Post";

    public string Module => ClassroomNotifications.Module;

    public async Task<IReadOnlyDictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IReadOnlyCollection<ContentRef> contents, CancellationToken cancellationToken = default)
    {
        var ids = contents.Where(c => c.Type == PostType).Select(c => c.Id).ToList();
        var posts = await db.Posts.AsNoTracking().Where(p => ids.Contains(p.Id) && !p.Deleted).ToListAsync(cancellationToken);
        var courseIds = posts.Select(p => p.CourseId).Distinct().ToList();
        var courses = await db.Courses.AsNoTracking().Where(c => courseIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var caller = await access.CallerAsync(viewerId, string.Empty, cancellationToken);
        var roles = new Dictionary<Guid, CourseRole>();
        foreach (var courseId in courseIds)
        {
            roles[courseId] = await access.RoleAsync(courseId, caller, cancellationToken);
        }

        var result = new Dictionary<ContentRef, ContentAccess>();
        foreach (var p in posts)
        {
            var role = roles[p.CourseId];
            if (!role.CanRead())
            {
                continue;
            }

            var course = courses[p.CourseId];
            result[new ContentRef(Module, PostType, p.Id)] = new ContentAccess(true, course.Status == CourseStatus.Actif, role.IsTeacher(), p.AuthorId,
                Label: $"Flux du cours {course.Title}");
        }

        return result;
    }

    public async Task OnCommentAddedAsync(CommentEvent comment, CancellationToken cancellationToken = default)
    {
        var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == comment.Content.Id, cancellationToken);
        if (post is null || post.AuthorId == comment.AuthorId)
        {
            return;
        }

        var course = await db.Courses.AsNoTracking().FirstAsync(c => c.Id == post.CourseId, cancellationToken);
        await ClassroomNotifications.PostCommentedAsync(notifier, course, post, comment.AuthorId, post.AuthorId, cancellationToken);
    }

    public Task OnCommentChangedAsync(CommentEvent comment, CommentChange change, string? reason, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task OnContentReportedAsync(ContentRef content, int activeReports, bool hide, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
