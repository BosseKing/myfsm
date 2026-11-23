using FsmHub.Modules.Classroom.Domain;
using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FsmHub.Modules.Classroom.Application;

/// <summary>
/// Flux du cours (annonces des enseignants, commentaires avec signalement et masquage à 3 signalements, comme
/// ailleurs) et supports organisés par chapitres (fichiers, liens, texte).
/// </summary>
internal sealed class ContentService(
    IClassroomDb db,
    ClassroomAccess access,
    IUserDirectory users,
    INotifier notifier,
    TimeProvider clock)
{
    // ======================= Flux =======================

    public async Task<IReadOnlyList<CoursePostDto>> FeedAsync(Caller caller, Guid courseId, CancellationToken ct)
    {
        var (course, role) = await ReadableAsync(caller, courseId, ct);
        var posts = await db.Posts.AsNoTracking().Where(p => p.CourseId == courseId && !p.Deleted)
            .OrderByDescending(p => p.CreatedAt).Take(100).ToListAsync(ct);
        var postIds = posts.Select(p => p.Id).ToList();
        var comments = await db.Comments.AsNoTracking().Where(c => postIds.Contains(c.PostId) && c.Status != CourseCommentStatus.Supprime)
            .OrderBy(c => c.CreatedAt).ToListAsync(ct);
        var commentIds = comments.Select(c => c.Id).ToList();
        var myReports = await db.CommentReports.Where(r => r.ReporterId == caller.UserId && commentIds.Contains(r.CommentId)).Select(r => r.CommentId).ToListAsync(ct);
        var teacherIds = await db.Teachers.Where(t => t.CourseId == courseId).Select(t => t.UserId).ToListAsync(ct);
        var people = await users.FindManyAsync(posts.Select(p => p.AuthorId).Concat(comments.Select(c => c.AuthorId)).Distinct(), ct);
        PersonRef Person(Guid id) => new(id, people.TryGetValue(id, out var u) ? $"{u.FirstName} {u.LastName}" : "Compte supprimé");

        var isTeacher = role.IsTeacher();
        var active = course.Status == CourseStatus.Actif;
        return posts.Select(p => new CoursePostDto(p.Id, Person(p.AuthorId), p.Body, p.CreatedAt, p.EditedAt, isTeacher && active, active,
            comments.Where(c => c.PostId == p.Id).Select(c => new CourseCommentDto(c.Id, c.ParentId, Person(c.AuthorId), teacherIds.Contains(c.AuthorId),
                c.Status == CourseCommentStatus.Masque && !isTeacher ? null : c.Body, c.Status, c.CreatedAt,
                active && (isTeacher || c.AuthorId == caller.UserId),
                active && c.AuthorId != caller.UserId && c.Status == CourseCommentStatus.Visible && !myReports.Contains(c.Id),
                myReports.Contains(c.Id))).ToList())).ToList();
    }

    public async Task<CoursePostDto> CreatePostAsync(Caller caller, Guid courseId, CoursePostRequest request, CancellationToken ct)
    {
        var course = await TeacherEditableAsync(caller, courseId, ct);
        var now = clock.GetUtcNow();
        var post = new CoursePost { Id = Guid.CreateVersion7(now), CourseId = courseId, AuthorId = caller.UserId, Body = Text(request.Body, ClassroomRules.PostMax), CreatedAt = now };
        db.Posts.Add(post);
        await db.SaveChangesAsync(ct);
        await ClassroomNotifications.PostAsync(notifier, course, post, ct);
        return (await FeedAsync(caller, courseId, ct)).First(p => p.Id == post.Id);
    }

    public async Task<CoursePostDto> UpdatePostAsync(Caller caller, Guid postId, CoursePostRequest request, CancellationToken ct)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.Deleted, ct) ?? throw ClassroomException.NotFound("Publication introuvable.");
        await TeacherEditableAsync(caller, post.CourseId, ct);
        post.Body = Text(request.Body, ClassroomRules.PostMax);
        post.EditedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return (await FeedAsync(caller, post.CourseId, ct)).First(p => p.Id == postId);
    }

    public async Task DeletePostAsync(Caller caller, Guid postId, CancellationToken ct)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.Deleted, ct) ?? throw ClassroomException.NotFound("Publication introuvable.");
        await TeacherEditableAsync(caller, post.CourseId, ct);
        post.Deleted = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CoursePostDto>> CommentAsync(Caller caller, Guid postId, CourseCommentRequest request, CancellationToken ct)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == postId && !p.Deleted, ct) ?? throw ClassroomException.NotFound("Publication introuvable.");
        var (course, _) = await ReadableAsync(caller, post.CourseId, ct);
        RequireActive(course);
        PostComment? parent = null;
        if (request.ParentId is { } parentId)
        {
            parent = await db.Comments.FirstOrDefaultAsync(c => c.Id == parentId && c.PostId == postId && c.Status == CourseCommentStatus.Visible, ct)
                ?? throw ClassroomException.NotFound("Commentaire introuvable.");
        }

        var now = clock.GetUtcNow();
        db.Comments.Add(new PostComment
        {
            Id = Guid.CreateVersion7(now),
            PostId = postId,
            CourseId = post.CourseId,
            AuthorId = caller.UserId,
            ParentId = parent?.ParentId ?? parent?.Id, // un seul niveau de réponses
            Body = Text(request.Body, ClassroomRules.CommentMax),
            Status = CourseCommentStatus.Visible,
            CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
        if (post.AuthorId != caller.UserId)
        {
            await ClassroomNotifications.PostCommentedAsync(notifier, course, post, caller.UserId, post.AuthorId, ct);
        }

        return await FeedAsync(caller, post.CourseId, ct);
    }

    public async Task<IReadOnlyList<CoursePostDto>> DeleteCommentAsync(Caller caller, Guid commentId, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.Status != CourseCommentStatus.Supprime, ct)
            ?? throw ClassroomException.NotFound("Commentaire introuvable.");
        var (course, role) = await ReadableAsync(caller, comment.CourseId, ct);
        RequireActive(course);
        if (comment.AuthorId != caller.UserId && !role.IsTeacher())
        {
            throw new ClassroomException(403, "not_allowed", "Tu ne peux supprimer que tes commentaires.");
        }

        comment.Status = CourseCommentStatus.Supprime;
        await db.SaveChangesAsync(ct);
        return await FeedAsync(caller, comment.CourseId, ct);
    }

    /// <summary>Un signalement par compte ; masqué au 3e (les enseignants du cours le voient et décident).</summary>
    public async Task<IReadOnlyList<CoursePostDto>> ReportCommentAsync(Caller caller, Guid commentId, CourseReportRequest request, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.Status == CourseCommentStatus.Visible, ct)
            ?? throw ClassroomException.NotFound("Commentaire introuvable.");
        await ReadableAsync(caller, comment.CourseId, ct);
        if (comment.AuthorId == caller.UserId)
        {
            throw new ClassroomException(400, "own_comment", "Tu ne peux pas signaler ton propre commentaire.");
        }

        if (await db.CommentReports.AnyAsync(r => r.CommentId == commentId && r.ReporterId == caller.UserId, ct))
        {
            throw new ClassroomException(409, "already_reported", "Tu as déjà signalé ce commentaire.");
        }

        db.CommentReports.Add(new CommentReport { CommentId = commentId, ReporterId = caller.UserId, Reason = request.Reason, CreatedAt = clock.GetUtcNow() });
        comment.ReportCount++;
        if (comment.ReportCount >= ModerationRules.ReportsToHide)
        {
            comment.Status = CourseCommentStatus.Masque;
        }

        await db.SaveChangesAsync(ct);
        return await FeedAsync(caller, comment.CourseId, ct);
    }

    public async Task<IReadOnlyList<CoursePostDto>> RestoreCommentAsync(Caller caller, Guid commentId, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.Status == CourseCommentStatus.Masque, ct)
            ?? throw ClassroomException.NotFound("Commentaire introuvable.");
        await TeacherEditableAsync(caller, comment.CourseId, ct);
        comment.Status = CourseCommentStatus.Visible;
        comment.ReportCount = 0;
        await db.CommentReports.Where(r => r.CommentId == commentId).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        return await FeedAsync(caller, comment.CourseId, ct);
    }

    // ======================= Supports =======================

    public async Task<IReadOnlyList<ChapterDto>> ChaptersAsync(Caller caller, Guid courseId, CancellationToken ct)
    {
        await ReadableAsync(caller, courseId, ct);
        var chapters = await db.Chapters.AsNoTracking().Where(c => c.CourseId == courseId).OrderBy(c => c.Position).ThenBy(c => c.CreatedAt).ToListAsync(ct);
        var materials = await db.Materials.AsNoTracking().Where(m => m.CourseId == courseId).OrderBy(m => m.Position).ThenBy(m => m.CreatedAt).ToListAsync(ct);
        var fileIds = materials.Where(m => m.FileId is not null).Select(m => m.FileId!.Value).ToList();
        var files = await db.Files.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, ct);
        return chapters.Select(c => new ChapterDto(c.Id, c.Title, c.Position, materials.Where(m => m.ChapterId == c.Id)
            .Select(m => new MaterialDto(m.Id, m.ChapterId, m.Kind, m.Title, m.Body, m.Url,
                m.FileId is { } f && files.TryGetValue(f, out var file) ? CourseFiles.ToDto(file) : null, m.CreatedAt)).ToList())).ToList();
    }

    public async Task<IReadOnlyList<ChapterDto>> CreateChapterAsync(Caller caller, Guid courseId, ChapterRequest request, CancellationToken ct)
    {
        await TeacherEditableAsync(caller, courseId, ct);
        var position = await db.Chapters.Where(c => c.CourseId == courseId).Select(c => (int?)c.Position).MaxAsync(ct) ?? -1;
        var now = clock.GetUtcNow();
        db.Chapters.Add(new Chapter { Id = Guid.CreateVersion7(now), CourseId = courseId, Title = Title(request.Title), Position = position + 1, CreatedAt = now });
        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, courseId, ct);
    }

    public async Task<IReadOnlyList<ChapterDto>> UpdateChapterAsync(Caller caller, Guid chapterId, ChapterRequest request, CancellationToken ct)
    {
        var chapter = await db.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId, ct) ?? throw ClassroomException.NotFound("Chapitre introuvable.");
        await TeacherEditableAsync(caller, chapter.CourseId, ct);
        chapter.Title = Title(request.Title);
        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, chapter.CourseId, ct);
    }

    /// <summary>Supprime le chapitre et ses supports (les fichiers détachés sont supprimés par le nettoyage).</summary>
    public async Task<IReadOnlyList<ChapterDto>> DeleteChapterAsync(Caller caller, Guid chapterId, CancellationToken ct)
    {
        var chapter = await db.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId, ct) ?? throw ClassroomException.NotFound("Chapitre introuvable.");
        await TeacherEditableAsync(caller, chapter.CourseId, ct);
        var materials = await db.Materials.Where(m => m.ChapterId == chapterId).ToListAsync(ct);
        await DetachAsync(materials.Where(m => m.FileId is not null).Select(m => m.FileId!.Value).ToList(), ct);
        db.Materials.RemoveRange(materials);
        db.Chapters.Remove(chapter);
        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, chapter.CourseId, ct);
    }

    public async Task<IReadOnlyList<ChapterDto>> ReorderChaptersAsync(Caller caller, Guid courseId, OrderRequest request, CancellationToken ct)
    {
        await TeacherEditableAsync(caller, courseId, ct);
        var chapters = await db.Chapters.Where(c => c.CourseId == courseId).ToListAsync(ct);
        ApplyOrder(chapters, request.Ids, c => c.Id, (c, p) => c.Position = p);
        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, courseId, ct);
    }

    public async Task<IReadOnlyList<ChapterDto>> CreateMaterialAsync(Caller caller, Guid courseId, MaterialRequest request, CancellationToken ct)
    {
        var course = await TeacherEditableAsync(caller, courseId, ct);
        var chapter = await db.Chapters.FirstOrDefaultAsync(c => c.Id == request.ChapterId && c.CourseId == courseId, ct)
            ?? throw ClassroomException.NotFound("Chapitre introuvable.");
        var now = clock.GetUtcNow();
        var material = new Material
        {
            Id = Guid.CreateVersion7(now),
            CourseId = courseId,
            ChapterId = chapter.Id,
            Kind = request.Kind,
            CreatedBy = caller.UserId,
            CreatedAt = now,
            Position = (await db.Materials.Where(m => m.ChapterId == chapter.Id).Select(m => (int?)m.Position).MaxAsync(ct) ?? -1) + 1,
        };
        await ApplyAsync(material, request, ct);
        db.Materials.Add(material);
        await db.SaveChangesAsync(ct);
        await ClassroomNotifications.MaterialAsync(notifier, course, material, caller.UserId, ct);
        return await ChaptersAsync(caller, courseId, ct);
    }

    public async Task<IReadOnlyList<ChapterDto>> UpdateMaterialAsync(Caller caller, Guid materialId, MaterialRequest request, CancellationToken ct)
    {
        var material = await db.Materials.FirstOrDefaultAsync(m => m.Id == materialId, ct) ?? throw ClassroomException.NotFound("Support introuvable.");
        await TeacherEditableAsync(caller, material.CourseId, ct);
        if (request.ChapterId != material.ChapterId)
        {
            if (!await db.Chapters.AnyAsync(c => c.Id == request.ChapterId && c.CourseId == material.CourseId, ct))
            {
                throw ClassroomException.NotFound("Chapitre introuvable.");
            }

            material.ChapterId = request.ChapterId;
        }

        var previousFile = material.FileId;
        await ApplyAsync(material, request, ct);
        if (previousFile is { } old && old != material.FileId)
        {
            await DetachAsync([old], ct);
        }

        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, material.CourseId, ct);
    }

    public async Task<IReadOnlyList<ChapterDto>> DeleteMaterialAsync(Caller caller, Guid materialId, CancellationToken ct)
    {
        var material = await db.Materials.FirstOrDefaultAsync(m => m.Id == materialId, ct) ?? throw ClassroomException.NotFound("Support introuvable.");
        await TeacherEditableAsync(caller, material.CourseId, ct);
        if (material.FileId is { } f)
        {
            await DetachAsync([f], ct);
        }

        db.Materials.Remove(material);
        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, material.CourseId, ct);
    }

    public async Task<IReadOnlyList<ChapterDto>> ReorderMaterialsAsync(Caller caller, Guid chapterId, OrderRequest request, CancellationToken ct)
    {
        var chapter = await db.Chapters.FirstOrDefaultAsync(c => c.Id == chapterId, ct) ?? throw ClassroomException.NotFound("Chapitre introuvable.");
        await TeacherEditableAsync(caller, chapter.CourseId, ct);
        var materials = await db.Materials.Where(m => m.ChapterId == chapterId).ToListAsync(ct);
        ApplyOrder(materials, request.Ids, m => m.Id, (m, p) => m.Position = p);
        await db.SaveChangesAsync(ct);
        return await ChaptersAsync(caller, chapter.CourseId, ct);
    }

    private async Task ApplyAsync(Material material, MaterialRequest r, CancellationToken ct)
    {
        material.Kind = r.Kind;
        material.Title = Title(r.Title);
        material.Body = null;
        material.Url = null;
        material.FileId = null;
        switch (r.Kind)
        {
            case MaterialKind.Texte:
                material.Body = Text(r.Body, ClassroomRules.DescriptionMax);
                break;
            case MaterialKind.Lien:
                if (!Uri.TryCreate(r.Url?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.ToString().Length > 1000)
                {
                    throw new ClassroomException(400, "invalid_url", "Le lien doit commencer par http:// ou https://.");
                }

                material.Url = uri.ToString();
                material.Body = string.IsNullOrWhiteSpace(r.Body) ? null : Text(r.Body, 500);
                break;
            default:
                var file = await db.Files.FirstOrDefaultAsync(f => f.Id == r.FileId && f.CourseId == material.CourseId && f.Purpose == FilePurpose.Support && !f.BlobDeleted, ct)
                    ?? throw new ClassroomException(400, "file_required", "Envoie d'abord le fichier du support.");
                if (file.Attached && !await db.Materials.AnyAsync(m => m.Id == material.Id && m.FileId == file.Id, ct))
                {
                    throw new ClassroomException(409, "file_in_use", "Ce fichier est déjà utilisé par un autre support : renvoie-le.");
                }

                file.Attached = true;
                material.FileId = file.Id;
                material.Body = string.IsNullOrWhiteSpace(r.Body) ? null : Text(r.Body, 500);
                break;
        }
    }

    /// <summary>Fichier détaché : supprimé par le nettoyage (CreatedAt remis à maintenant : 24 h de délai pour l'annuler).</summary>
    private async Task DetachAsync(IReadOnlyCollection<Guid> fileIds, CancellationToken ct)
    {
        if (fileIds.Count == 0)
        {
            return;
        }

        var now = clock.GetUtcNow();
        foreach (var file in await db.Files.Where(f => fileIds.Contains(f.Id)).ToListAsync(ct))
        {
            file.Attached = false;
            file.CreatedAt = now;
        }
    }

    // ======================= Aides =======================

    private async Task<(Course Course, CourseRole Role)> ReadableAsync(Caller caller, Guid courseId, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courseId, ct) ?? throw ClassroomException.NotFound("Cours introuvable.");
        var role = await access.RoleAsync(courseId, caller, ct);
        if (!role.CanRead())
        {
            // Ancien inscrit : seulement ses rendus et ses notes.
            throw ClassroomException.NotFound("Cours introuvable.");
        }

        return (course, role);
    }

    private async Task<Course> TeacherEditableAsync(Caller caller, Guid courseId, CancellationToken ct)
    {
        var (course, role) = await ReadableAsync(caller, courseId, ct);
        if (!role.IsTeacher())
        {
            throw new ClassroomException(403, "teachers_only", "Réservé aux enseignants du cours.");
        }

        RequireActive(course);
        return course;
    }

    private static void RequireActive(Course course)
    {
        if (course.Status == CourseStatus.Archive)
        {
            throw ClassroomException.Archived();
        }
    }

    private static void ApplyOrder<T>(List<T> items, IReadOnlyList<Guid> ids, Func<T, Guid> key, Action<T, int> set)
    {
        var order = (ids ?? []).Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        var position = order.Count;
        foreach (var item in items.OrderBy(i => order.GetValueOrDefault(key(i), int.MaxValue)))
        {
            set(item, order.TryGetValue(key(item), out var p) ? p : position++);
        }
    }

    private static string Title(string? value)
    {
        var t = value?.Trim() ?? string.Empty;
        return t.Length is >= 1 and <= ClassroomRules.TitleMax
            ? t
            : throw new ClassroomException(400, "invalid_title", $"Le titre doit faire entre 1 et {ClassroomRules.TitleMax} caractères.");
    }

    private static string Text(string? value, int max)
    {
        var t = value?.Trim() ?? string.Empty;
        if (t.Length == 0)
        {
            throw new ClassroomException(400, "empty_text", "Le texte est vide.");
        }

        return t.Length <= max ? t : throw new ClassroomException(400, "text_too_long", $"{max} caractères au plus.");
    }
}
