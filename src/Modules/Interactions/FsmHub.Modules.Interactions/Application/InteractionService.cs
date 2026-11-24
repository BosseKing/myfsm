using FsmHub.Modules.Identity.Contracts;
using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Interactions.Domain;
using FsmHub.Modules.Network.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FsmHub.Modules.Interactions.Application;

internal interface IInteractionsDb
{
    DbSet<Comment> Comments { get; }
    DbSet<Report> Reports { get; }
    DbSet<ModerationLog> Log { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

internal sealed class InteractionException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

// ======================= Réponses et requêtes =======================

public sealed record InteractionAuthor(Guid UserId, string Name, string Role, string? Handle, string? AvatarUrl);

// Body : null pour un commentaire masqué (sauf pour son auteur et les modérateurs) ou retiré. ReportCount : modérateurs seulement.
// Retiré par la modération : seul son auteur le voit encore (Status Supprime, DeletedBy Moderation, RemovalReason = motif).
public sealed record InteractionComment(
    Guid Id, Guid? ParentId, InteractionAuthor Author, string? Body, InteractionCommentStatus Status, DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt, bool IsMine, bool CanDelete, bool CanReport, bool ReportedByMe, bool CanModerate, int ReportCount,
    CommentDeletedBy? DeletedBy = null, string? RemovalReason = null);

public sealed record InteractionThread(ContentRef Content, bool CanComment, bool CanModerate, int Count, IReadOnlyList<InteractionComment> Comments);

public sealed record ThreadsRequest(IReadOnlyList<ContentRef> Contents);

public sealed record NewCommentRequest(ContentRef Content, string Body, Guid? ParentId);

public sealed record InteractionReportRequest(ReportReason Reason, string? Comment);

public sealed record InteractionContentReport(ContentRef Content, ReportReason Reason, string? Comment);

public sealed record CommentDecisionRequest(ReportReason? Reason, string? Note);

// Priority : à traiter d'abord (clubs et groupes : transmis à l'administration).
public sealed record CommentQueueItem(
    InteractionComment Comment, ContentRef Content, string? ContentLabel, IReadOnlyDictionary<string, int> Reasons, IReadOnlyList<string> ReportComments,
    string? Scope = null, bool Priority = false);

/// <summary>
/// Moteur d'interactions : commentaires (réponses sur un niveau), signalements (commentaires et contenus, masquage au
/// 3e), trace de modération. Il ne décide JAMAIS seul qui peut voir quoi : chaque module répond par lots
/// (<see cref="IInteractionModule.AccessAsync"/>), et un contenu absent de la réponse est interdit.
/// </summary>
internal sealed partial class InteractionService(
    IInteractionsDb db,
    IServiceProvider services,
    IUserDirectory users,
    IProfileDirectory profiles,
    IBlockList blocks,
    IPostingSuspension suspensions,
    TimeProvider clock,
    ILogger<InteractionService> logger) : IInteractions
{
    // Modules résolus à la première utilisation : leurs services peuvent eux-mêmes dépendre d'IInteractions.
    private Dictionary<string, IInteractionModule>? _resolved;

    private Dictionary<string, IInteractionModule> _modules =>
        _resolved ??= services.GetServices<IInteractionModule>().ToDictionary(m => m.Module, StringComparer.Ordinal);

    // ======================= Accès (par lots, absent = interdit) =======================

    private async Task<Dictionary<ContentRef, ContentAccess>> AccessAsync(Guid viewerId, IEnumerable<ContentRef> contents, CancellationToken ct)
    {
        var result = new Dictionary<ContentRef, ContentAccess>();
        foreach (var group in contents.Distinct().GroupBy(c => c.Module))
        {
            if (!_modules.TryGetValue(group.Key, out var module))
            {
                continue;
            }

            foreach (var (content, access) in await module.AccessAsync(viewerId, group.ToList(), ct))
            {
                if (access.CanView)
                {
                    result[content] = access;
                }
            }
        }

        return result;
    }

    private async Task<HashSet<Guid>> ModeratedAsync(Guid viewerId, IReadOnlyCollection<Comment> comments, IReadOnlyDictionary<ContentRef, ContentAccess> access, CancellationToken ct)
    {
        var moderated = comments.Where(c => access.TryGetValue(Ref(c), out var a) && a.CanModerate).Select(c => c.Id).ToHashSet();
        foreach (var group in comments.Where(c => !moderated.Contains(c.Id)).GroupBy(c => c.Module))
        {
            if (_modules.TryGetValue(group.Key, out var module))
            {
                moderated.UnionWith(await module.ExtraModeratedCommentsAsync(viewerId, group.Select(c => Event(c, null, null)).ToList(), ct));
            }
        }

        return moderated;
    }

    private static string DisplayName(string first, string last, string role, bool shortName) =>
        !shortName || role is "Admin" or "Enseignant" || string.IsNullOrWhiteSpace(last)
            ? $"{first} {last}".Trim()
            : $"{first} {char.ToUpperInvariant(last.Trim()[0])}.";

    private static ContentRef Ref(Comment c) => new(c.Module, c.ContentType, c.ContentId);

    private static CommentEvent Event(Comment c, Guid? parentAuthorId, Guid? actorId) => new(c.Id, Ref(c), c.AuthorId, c.ParentId, parentAuthorId, actorId);

    // ======================= Fils de commentaires =======================

    /// <summary>Fils de plusieurs contenus en une fois (accès, auteurs, blocages et signalements chargés par lots).</summary>
    public async Task<IReadOnlyList<InteractionThread>> ThreadsAsync(Guid viewerId, IReadOnlyList<ContentRef> contents, CancellationToken ct)
    {
        var requested = (contents ?? []).Distinct().ToList();
        if (requested.Any(c => c is null || c.Module is null || c.Type is null))
        {
            throw Invalid();
        }

        if (requested.Count > InteractionRules.MaxThreadsPerRequest)
        {
            throw new InteractionException(400, "too_many_contents", $"{InteractionRules.MaxThreadsPerRequest} contenus au plus par appel.");
        }

        var access = await AccessAsync(viewerId, requested, ct);
        var visible = requested.Where(access.ContainsKey).ToList();
        if (visible.Count == 0)
        {
            return [];
        }

        var comments = new List<Comment>();
        foreach (var group in visible.GroupBy(c => (c.Module, c.Type)))
        {
            var ids = group.Select(c => c.Id).ToList();
            comments.AddRange(await db.Comments.AsNoTracking()
                .Where(c => c.Module == group.Key.Module && c.ContentType == group.Key.Type && ids.Contains(c.ContentId)
                    && (c.Status != InteractionCommentStatus.Supprime || (c.AuthorId == viewerId && c.DeletedBy == CommentDeletedBy.Moderation)))
                .OrderBy(c => c.CreatedAt).ToListAsync(ct));
        }

        var hidden = await blocks.HiddenForAsync(viewerId, ct);
        if (comments.Any(c => hidden.Contains(c.AuthorId)))
        {
            // Un auteur ne peut pas échapper à ses modérateurs en les bloquant : le blocage ne cache que les autres commentaires.
            var moderated = await ModeratedAsync(viewerId, comments.Where(c => hidden.Contains(c.AuthorId)).ToList(), access, ct);
            comments = comments.Where(c => !hidden.Contains(c.AuthorId) || moderated.Contains(c.Id)).ToList();
        }

        var dtos = await DtosAsync(viewerId, comments, access, ct);
        return visible.Select(content =>
        {
            var list = comments.Where(c => Ref(c) == content).Select(c => dtos[c.Id]).ToList();
            var a = access[content];
            return new InteractionThread(content, a.CanComment, a.CanModerate, list.Count(c => c.Status == InteractionCommentStatus.Visible), list);
        }).ToList();
    }

    private async Task<Dictionary<Guid, InteractionComment>> DtosAsync(Guid viewerId, IReadOnlyCollection<Comment> comments, IReadOnlyDictionary<ContentRef, ContentAccess> access, CancellationToken ct)
    {
        var ids = comments.Select(c => c.Id).ToList();
        var authorIds = comments.Select(c => c.AuthorId).Distinct().ToList();
        var people = await users.FindManyAsync(authorIds, ct);
        var cards = await profiles.CardsAsync(viewerId, authorIds, ct);
        var mine = (await db.Reports.Where(r => r.ReporterId == viewerId && r.TargetType == InteractionRules.CommentType && r.Active && ids.Contains(r.TargetId))
            .Select(r => r.TargetId).ToListAsync(ct)).ToHashSet();
        var moderated = await ModeratedAsync(viewerId, comments, access, ct);
        return comments.ToDictionary(c => c.Id, c =>
        {
            var moderator = moderated.Contains(c.Id);
            var isMine = c.AuthorId == viewerId;
            // Supprimer : l'auteur, ou l'auteur du contenu. Un modérateur, lui, retire (CanModerate, motif obligatoire).
            var canDelete = isMine || (access.TryGetValue(Ref(c), out var a) && a.CanDeleteComments);
            var shortNames = access.TryGetValue(Ref(c), out var ca) && ca.ShortAuthorNames;
            var author = people.TryGetValue(c.AuthorId, out var u)
                ? new InteractionAuthor(c.AuthorId, DisplayName(u.FirstName, u.LastName, u.Role, shortNames), u.Role,
                    cards.GetValueOrDefault(c.AuthorId)?.Handle, cards.GetValueOrDefault(c.AuthorId)?.AvatarUrl)
                : new InteractionAuthor(c.AuthorId, "Compte supprimé", string.Empty, null, null);
            var removed = c.Status == InteractionCommentStatus.Supprime;
            return new InteractionComment(c.Id, c.ParentId, author,
                removed || (c.Status == InteractionCommentStatus.Masque && !moderator && !isMine) ? null : c.Body,
                c.Status, c.CreatedAt, c.EditedAt, isMine, canDelete && !removed,
                !isMine && c.Status == InteractionCommentStatus.Visible && !mine.Contains(c.Id), mine.Contains(c.Id), moderator && !removed,
                moderator ? c.ReportCount : 0, removed ? c.DeletedBy : null, removed ? c.RemovalReason : null);
        });
    }

    public async Task<InteractionThread> ThreadAsync(Guid viewerId, ContentRef content, CancellationToken ct) =>
        (await ThreadsAsync(viewerId, [content], ct)).FirstOrDefault() ?? throw NotFound();

    // ======================= Écrire, supprimer =======================

    public async Task<InteractionThread> CommentAsync(Guid viewerId, NewCommentRequest request, CancellationToken ct)
    {
        if (request.Content is not { Module: not null, Type: not null })
        {
            throw Invalid();
        }

        var access = (await AccessAsync(viewerId, [request.Content], ct)).GetValueOrDefault(request.Content) ?? throw NotFound();
        if (!access.CanComment)
        {
            throw new InteractionException(403, "comments_closed", "Les commentaires sont fermés pour ce contenu.");
        }

        if (await suspensions.ActiveAsync(viewerId, ct) is { } ban)
        {
            throw new InteractionException(403, "posting_suspended", $"Tu ne peux plus publier ni commenter jusqu'au {ban.Until:dd/MM/yyyy}.");
        }

        var body = request.Body?.Trim() ?? string.Empty;
        if (body.Length is 0 or > InteractionRules.CommentMax)
        {
            throw new InteractionException(400, "invalid_comment", $"Le commentaire doit faire entre 1 et {InteractionRules.CommentMax} caractères.");
        }

        var now = clock.GetUtcNow();
        var hourAgo = now.AddHours(-1);
        if (await db.Comments.CountAsync(c => c.AuthorId == viewerId && c.Module == request.Content.Module && c.CreatedAt > hourAgo, ct) >= InteractionRules.CommentsPerHour)
        {
            LogRateLimited(viewerId, request.Content.Module);
            throw new InteractionException(429, "comment_rate_limited", $"{InteractionRules.CommentsPerHour} commentaires par heure au plus : réessaie plus tard.");
        }

        Comment? parent = null;
        if (request.ParentId is { } parentId)
        {
            var hidden = await blocks.HiddenForAsync(viewerId, ct);
            parent = await db.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == parentId && c.Module == request.Content.Module
                && c.ContentType == request.Content.Type && c.ContentId == request.Content.Id && c.Status == InteractionCommentStatus.Visible, ct);
            if (parent is null || hidden.Contains(parent.AuthorId))
            {
                throw new InteractionException(404, "comment_not_found", "Commentaire introuvable.");
            }
        }

        var comment = new Comment
        {
            Id = Guid.CreateVersion7(now),
            Module = request.Content.Module,
            ContentType = request.Content.Type,
            ContentId = request.Content.Id,
            ParentId = parent?.ParentId ?? parent?.Id, // un seul niveau de réponses
            AuthorId = viewerId,
            Body = body,
            Status = InteractionCommentStatus.Visible,
            CreatedAt = now,
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);
        await _modules[comment.Module].OnCommentAddedAsync(Event(comment, parent?.AuthorId, viewerId), ct);
        return await ThreadAsync(viewerId, request.Content, ct);
    }

    /// <summary>Suppression par son auteur, ou par l'auteur du contenu (tracée). Un modérateur retire (motif obligatoire).</summary>
    public async Task<InteractionThread> DeleteAsync(Guid viewerId, Guid commentId, CancellationToken ct)
    {
        var (comment, moderator, access) = await LoadAsync(viewerId, commentId, ct);
        if (comment.AuthorId != viewerId && !moderator && !access.CanDeleteComments)
        {
            throw new InteractionException(403, "not_allowed", "Tu ne peux supprimer que tes commentaires.");
        }

        // Un modérateur qui n'est ni l'auteur ni l'auteur du contenu ne « supprime » pas : il retire, avec un motif
        // montré à l'auteur et tracé (POST …/moderation/remove).
        if (comment.AuthorId != viewerId && !access.CanDeleteComments)
        {
            throw new InteractionException(400, "note_required", "Pour retirer le commentaire d'un autre, indique un motif : son auteur le verra.");
        }

        comment.Status = InteractionCommentStatus.Supprime;
        comment.DeletedBy = comment.AuthorId == viewerId ? CommentDeletedBy.Auteur : CommentDeletedBy.AuteurContenu;
        await DeactivateReportsAsync(comment.Module, InteractionRules.CommentType, comment.Id, ct);
        if (comment.AuthorId != viewerId || comment.ReportCount > 0 || comment.Status == InteractionCommentStatus.Masque)
        {
            // Trace : suppression par un autre, ou par l'auteur d'un commentaire signalé ou masqué (le texte reste en base).
            await AddLogAsync(comment, viewerId, comment.AuthorId == viewerId ? "SuppressionParAuteur" : "Suppression", null,
                comment.AuthorId == viewerId ? $"{comment.ReportCount} signalement(s) en attente" : null, ct);
        }

        await db.SaveChangesAsync(ct);
        await _modules[comment.Module].OnCommentChangedAsync(Event(comment, null, viewerId), CommentChange.Supprime, null, ct);
        return await ThreadAsync(viewerId, Ref(comment), ct);
    }

    // ======================= Signalements =======================

    /// <summary>Un signalement actif par compte ; masqué au 3e (les modérateurs le voient et décident).</summary>
    public async Task ReportCommentAsync(Guid viewerId, Guid commentId, InteractionReportRequest request, CancellationToken ct)
    {
        var (comment, _, _) = await LoadAsync(viewerId, commentId, ct);
        if (comment.AuthorId == viewerId)
        {
            throw new InteractionException(400, "own_comment", "Tu ne peux pas signaler ton propre commentaire.");
        }

        if (comment.Status != InteractionCommentStatus.Visible)
        {
            throw new InteractionException(409, "not_reportable", "Ce commentaire est déjà en attente de modération.");
        }

        await AddReportAsync(comment.Module, InteractionRules.CommentType, comment.Id, viewerId, request.Reason, request.Comment, ct);
        await SaveReportAsync(ct);
        // Compté en base après l'enregistrement : deux signalements simultanés ne peuvent pas « sauter » le 3e.
        comment.ReportCount = await db.Reports.CountAsync(r => r.Module == comment.Module && r.TargetType == InteractionRules.CommentType
            && r.TargetId == comment.Id && r.Active, ct);
        var hidden = comment.ReportCount >= ModerationRules.ReportsToHide && comment.Status == InteractionCommentStatus.Visible;
        if (hidden)
        {
            comment.Status = InteractionCommentStatus.Masque;
            db.Log.Add(NewLog(comment.Module, InteractionRules.CommentType, comment.Id, comment.AuthorId, null, "Automatique", "MasquageAutomatique",
                null, $"{comment.ReportCount} signalements"));
            LogAutoHidden(comment.Id, comment.ReportCount);
        }

        await db.SaveChangesAsync(ct);
        await _modules[comment.Module].OnCommentChangedAsync(Event(comment, null, null), hidden ? CommentChange.Masque : CommentChange.Signale, null, ct);
    }

    /// <summary>Signalement d'un contenu : le module masque son contenu au 3e signalement s'il l'a demandé.</summary>
    public async Task ReportContentAsync(Guid viewerId, InteractionContentReport request, CancellationToken ct)
    {
        if (request.Content is not { Module: not null, Type: not null })
        {
            throw Invalid();
        }

        var access = (await AccessAsync(viewerId, [request.Content], ct)).GetValueOrDefault(request.Content) ?? throw NotFound();
        if (access.OwnerId == viewerId)
        {
            throw new InteractionException(400, "own_content", "Tu ne peux pas signaler ton propre contenu.");
        }

        var c = request.Content;
        await AddReportAsync(c.Module, c.Type, c.Id, viewerId, request.Reason, request.Comment, ct);
        await SaveReportAsync(ct);
        var active = await db.Reports.CountAsync(r => r.Module == c.Module && r.TargetType == c.Type && r.TargetId == c.Id && r.Active, ct);
        // « >= » (pas « == ») : deux signalements simultanés ne font pas sauter le seuil. Une seule trace de masquage
        // automatique par série de signalements ; le module ne masque qu'un contenu encore visible.
        var hide = access.HideOnReports && active >= ModerationRules.ReportsToHide;
        var firstActive = hide ? await db.Reports.Where(r => r.Module == c.Module && r.TargetType == c.Type && r.TargetId == c.Id && r.Active).MinAsync(r => r.CreatedAt, ct) : default;
        if (hide && !await db.Log.AnyAsync(l => l.Module == c.Module && l.TargetType == c.Type && l.TargetId == c.Id
                && l.Action == "MasquageAutomatique" && l.CreatedAt >= firstActive, ct))
        {
            db.Log.Add(NewLog(c.Module, c.Type, c.Id, access.OwnerId, null, "Automatique", "MasquageAutomatique", null, $"{active} signalements"));
            await db.SaveChangesAsync(ct);
        }

        await _modules[c.Module].OnContentReportedAsync(c, active, hide, ct);
    }

    private async Task AddReportAsync(string module, string type, Guid targetId, Guid reporterId, ReportReason reason, string? comment, CancellationToken ct)
    {
        if (!Enum.IsDefined(reason))
        {
            throw Invalid();
        }

        if (await db.Reports.AnyAsync(r => r.Module == module && r.TargetType == type && r.TargetId == targetId && r.ReporterId == reporterId && r.Active, ct))
        {
            throw new InteractionException(409, "already_reported", "Tu as déjà signalé ce contenu.");
        }

        var hourAgo = clock.GetUtcNow().AddHours(-1);
        if (await db.Reports.CountAsync(r => r.ReporterId == reporterId && r.Module == module && r.CreatedAt > hourAgo, ct) >= InteractionRules.ReportsPerHour)
        {
            throw new InteractionException(429, "report_rate_limited", $"{InteractionRules.ReportsPerHour} signalements par heure au plus : réessaie plus tard.");
        }

        db.Reports.Add(new Report
        {
            Id = Guid.CreateVersion7(clock.GetUtcNow()),
            Module = module,
            TargetType = type,
            TargetId = targetId,
            ReporterId = reporterId,
            Reason = reason,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim()[..Math.Min(comment.Trim().Length, InteractionRules.ReportCommentMax)],
            CreatedAt = clock.GetUtcNow(),
        });
    }

    private async Task SaveReportAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Double clic : le signalement existe déjà (index unique).
            throw new InteractionException(409, "already_reported", "Tu as déjà signalé ce contenu.");
        }
    }

    // ======================= Modération des commentaires =======================

    /// <summary>Retirer (motif), rétablir un commentaire masqué, ou rejeter ses signalements. Toujours tracé.</summary>
    public async Task ModerateCommentAsync(Guid viewerId, Guid commentId, string decision, CommentDecisionRequest request, CancellationToken ct)
    {
        var (comment, moderator, _) = await LoadAsync(viewerId, commentId, ct);
        if (!moderator)
        {
            throw new InteractionException(403, "not_moderator", "Réservé aux modérateurs de ce contenu.");
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim()[..Math.Min(request.Note.Trim().Length, InteractionRules.NoteMax)];
        CommentChange? change;
        switch (decision)
        {
            case "remove":
                if (comment.Status == InteractionCommentStatus.Supprime)
                {
                    throw new InteractionException(409, "already_removed", "Ce commentaire est déjà retiré.");
                }

                if (note is null && request.Reason is null)
                {
                    throw new InteractionException(400, "note_required", "Indique pourquoi le commentaire est retiré : son auteur verra ce motif.");
                }

                comment.Status = InteractionCommentStatus.Supprime;
                comment.DeletedBy = CommentDeletedBy.Moderation;
                comment.RemovalReason = note ?? (request.Reason is { } r ? r.ToString() : null);
                change = CommentChange.Retire;
                await AddLogAsync(comment, viewerId, "Retrait", request.Reason?.ToString(), note, ct);
                break;
            case "restore":
                if (comment.Status != InteractionCommentStatus.Masque)
                {
                    throw new InteractionException(409, "not_hidden", "Ce commentaire n'est pas masqué.");
                }

                comment.Status = InteractionCommentStatus.Visible;
                change = CommentChange.Retabli;
                await AddLogAsync(comment, viewerId, "Retablissement", null, note, ct);
                break;
            case "dismiss":
                change = null;
                await AddLogAsync(comment, viewerId, "SignalementsRejetes", null, note, ct);
                break;
            default:
                throw new InteractionException(400, "unknown_decision", "Décision inconnue.");
        }

        comment.ReportCount = 0;
        await DeactivateReportsAsync(comment.Module, InteractionRules.CommentType, comment.Id, ct);
        await db.SaveChangesAsync(ct);
        if (change is { } c)
        {
            await _modules[comment.Module].OnCommentChangedAsync(Event(comment, null, viewerId), c, note ?? request.Reason?.ToString(), ct);
        }
    }

    /// <summary>Commentaires masqués ou signalés que ce compte peut modérer (de tous les modules, ou d'un seul).</summary>
    public async Task<IReadOnlyList<CommentQueueItem>> QueueAsync(Guid viewerId, string? module, CancellationToken ct, string? scope = null)
    {
        var query = db.Comments.AsNoTracking().Where(c => c.Status == InteractionCommentStatus.Masque || (c.Status == InteractionCommentStatus.Visible && c.ReportCount > 0));
        if (module is not null)
        {
            query = query.Where(c => c.Module == module);
        }

        // Tous les commentaires en attente du module (bornés par la modération elle-même), filtrés par droits PUIS limités :
        // des commentaires d'ailleurs ne peuvent pas évincer ceux que ce compte modère.
        var candidates = await query.OrderByDescending(c => c.Status == InteractionCommentStatus.Masque).ThenByDescending(c => c.ReportCount).ToListAsync(ct);
        var access = await AccessAsync(viewerId, candidates.Select(Ref), ct);
        var readable = candidates.Where(c => access.ContainsKey(Ref(c))).ToList();
        var moderated = await ModeratedAsync(viewerId, readable, access, ct);
        var allowed = readable.Where(c => moderated.Contains(c.Id) && (scope is null || access[Ref(c)].Scope == scope)).ToList();
        var priority = new HashSet<Guid>();
        foreach (var group in allowed.GroupBy(c => c.Module))
        {
            if (_modules.TryGetValue(group.Key, out var m))
            {
                priority.UnionWith(await m.PriorityCommentsAsync(viewerId, group.Select(c => Event(c, null, null)).ToList(), ct));
            }
        }

        var items = allowed.OrderByDescending(c => priority.Contains(c.Id)).Take(InteractionRules.QueueMax).ToList();
        var dtos = await DtosAsync(viewerId, items, access, ct);
        var ids = items.Select(c => c.Id).ToList();
        var reports = await db.Reports.AsNoTracking().Where(r => r.TargetType == InteractionRules.CommentType && r.Active && ids.Contains(r.TargetId)).ToListAsync(ct);
        return items.Select(c =>
        {
            var mine = reports.Where(r => r.TargetId == c.Id).ToList();
            return new CommentQueueItem(dtos[c.Id], Ref(c), access[Ref(c)].Label,
                mine.GroupBy(r => r.Reason.ToString()).ToDictionary(g => g.Key, g => g.Count()),
                mine.Where(r => r.Comment is not null).Select(r => r.Comment!).ToList(), access[Ref(c)].Scope, priority.Contains(c.Id));
        }).ToList();
    }

    private async Task<(Comment Comment, bool Moderator, ContentAccess Access)> LoadAsync(Guid viewerId, Guid commentId, CancellationToken ct)
    {
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId && c.Status != InteractionCommentStatus.Supprime, ct) ?? throw NotFound();
        var access = await AccessAsync(viewerId, [Ref(comment)], ct);
        if (!access.ContainsKey(Ref(comment)))
        {
            throw NotFound();
        }

        // Blocage : ignoré pour un modérateur (bloquer ses modérateurs ne doit pas soustraire un commentaire à la modération).
        var moderator = (await ModeratedAsync(viewerId, [comment], access, ct)).Contains(comment.Id);
        if (!moderator && (await blocks.HiddenForAsync(viewerId, ct)).Contains(comment.AuthorId))
        {
            throw NotFound();
        }

        return (comment, moderator, access[Ref(comment)]);
    }

    private async Task DeactivateReportsAsync(string module, string type, Guid targetId, CancellationToken ct) =>
        await db.Reports.Where(r => r.Module == module && r.TargetType == type && r.TargetId == targetId && r.Active)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Active, false), ct);

    private async Task AddLogAsync(Comment c, Guid actorId, string action, string? reason, string? note, CancellationToken ct)
    {
        var actor = await users.FindAsync(actorId, ct);
        db.Log.Add(NewLog(c.Module, InteractionRules.CommentType, c.Id, c.AuthorId, actorId, actor is null ? "?" : $"{actor.FirstName} {actor.LastName}", action, reason, note));
    }

    private ModerationLog NewLog(string module, string type, Guid targetId, Guid? targetUserId, Guid? actorId, string actorName, string action, string? reason, string? note) => new()
    {
        Id = Guid.CreateVersion7(clock.GetUtcNow()),
        Module = module,
        TargetType = type,
        TargetId = targetId,
        TargetUserId = targetUserId,
        ActorId = actorId,
        ActorName = actorName,
        Action = action,
        Reason = reason,
        Note = note,
        CreatedAt = clock.GetUtcNow(),
    };

    private static InteractionException Invalid() => new(400, "invalid_request", "Requête invalide.");

    private static InteractionException NotFound() => new(404, "not_found", "Contenu introuvable.");

    // ======================= Services pour les modules (IInteractions) =======================

    public Task<int> RecentCommentCountAsync(string module, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.Comments.CountAsync(c => c.Module == module && c.CreatedAt >= since && c.Status != InteractionCommentStatus.Supprime, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> CommentCountsAsync(string module, string type, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        await db.Comments.AsNoTracking().Where(c => c.Module == module && c.ContentType == type && ids.Contains(c.ContentId) && c.Status == InteractionCommentStatus.Visible)
            .GroupBy(c => c.ContentId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);

    public async Task<IReadOnlyList<ReportSummary>> OpenReportsAsync(string module, bool includeComments = false, CancellationToken cancellationToken = default)
    {
        var reports = await db.Reports.AsNoTracking().Where(r => r.Module == module && r.Active && (includeComments || r.TargetType != InteractionRules.CommentType))
            .OrderByDescending(r => r.CreatedAt).ToListAsync(cancellationToken); // pas de troncature : sert à des décisions de droits
        var commentIds = reports.Where(r => r.TargetType == InteractionRules.CommentType).Select(r => r.TargetId).Distinct().ToList();
        var parents = commentIds.Count == 0 ? [] : await db.Comments.AsNoTracking().Where(c => commentIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => new ContentRef(c.Module, c.ContentType, c.ContentId), cancellationToken);
        return reports.GroupBy(r => (r.TargetType, r.TargetId))
            .Select(g => new ReportSummary(new ContentRef(module, g.Key.TargetType, g.Key.TargetId), g.Count(),
                g.GroupBy(r => r.Reason.ToString()).ToDictionary(x => x.Key, x => x.Count()),
                g.Where(r => r.Comment is not null).Select(r => r.Comment!).ToList(), g.Max(r => r.CreatedAt), g.Min(r => r.CreatedAt),
                parents.GetValueOrDefault(g.Key.TargetId)))
            .OrderByDescending(r => r.Count).ThenByDescending(r => r.LastAt).ToList();
    }

    public async Task<CommentEvent?> FindCommentAsync(Guid commentId, CancellationToken cancellationToken = default) =>
        await db.Comments.AsNoTracking().Where(c => c.Id == commentId).FirstOrDefaultAsync(cancellationToken) is { } c ? Event(c, null, null) : null;

    public async Task<IReadOnlySet<Guid>> ReportedByAsync(Guid viewerId, string module, string type, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default) =>
        (await db.Reports.AsNoTracking().Where(r => r.Module == module && r.TargetType == type && r.ReporterId == viewerId && r.Active && ids.Contains(r.TargetId))
            .Select(r => r.TargetId).ToListAsync(cancellationToken)).ToHashSet();

    public Task ClearReportsAsync(ContentRef content, CancellationToken cancellationToken = default) =>
        DeactivateReportsAsync(content.Module, content.Type, content.Id, cancellationToken);

    public async Task LogAsync(ModerationEntry entry, CancellationToken cancellationToken = default)
    {
        db.Log.Add(new ModerationLog
        {
            Id = Guid.CreateVersion7(entry.At),
            Module = entry.Target.Module,
            TargetType = entry.Target.Type,
            TargetId = entry.Target.Id,
            TargetUserId = entry.TargetUserId,
            ActorId = entry.ActorId,
            ActorName = entry.ActorName,
            Action = entry.Action,
            Reason = entry.Reason,
            Note = entry.Note,
            CreatedAt = entry.At,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ModerationEntry>> HistoryAsync(string module, ContentRef? target, int take = 100, CancellationToken cancellationToken = default)
    {
        var query = db.Log.AsNoTracking().Where(l => l.Module == module);
        if (target is not null)
        {
            query = query.Where(l => l.TargetType == target.Type && l.TargetId == target.Id);
        }

        return (await query.OrderByDescending(l => l.CreatedAt).Take(Math.Clamp(take, 1, 500)).ToListAsync(cancellationToken))
            .Select(l => new ModerationEntry(new ContentRef(l.Module, l.TargetType, l.TargetId), l.TargetUserId, l.ActorId, l.ActorName,
                l.Action, l.Reason, l.Note, l.CreatedAt)).ToList();
    }

    public async Task<int> CommentQueueCountAsync(Guid viewerId, string module, CancellationToken cancellationToken = default) =>
        (await QueueAsync(viewerId, module, cancellationToken)).Count;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Anti-spam : le compte {UserId} a atteint la limite de commentaires par heure ({Module}).")]
    private partial void LogRateLimited(Guid userId, string module);

    [LoggerMessage(Level = LogLevel.Information, Message = "Commentaire {CommentId} masqué automatiquement ({Count} signalements).")]
    private partial void LogAutoHidden(Guid commentId, int count);
}
