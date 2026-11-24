using FsmHub.Modules.Interactions.Contracts;

namespace FsmHub.Modules.Communities.Application;

/// <summary>Publications des clubs et des groupes pour le moteur d'interactions (commentaires, signalements).</summary>
internal static class CommunityContent
{
    public const string Module = CommunityNotifications.Module;
    public const string PostType = "Post";

    /// <summary>Type des commentaires dans le moteur (signalements, trace).</summary>
    public const string CommentType = "Comment";

    public static ContentRef Ref(Guid postId) => new(Module, PostType, postId);

    /// <summary>Publication concernée par un signalement (la publication elle-même, ou celle du commentaire).</summary>
    public static Guid? PostIdOf(ReportSummary r) =>
        r.Content.Type == PostType ? r.Content.Id : r.Parent?.Type == PostType ? r.Parent.Id : null;
}
