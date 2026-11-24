using FsmHub.Modules.Interactions.Contracts;

namespace FsmHub.Modules.Announcements.Application;

/// <summary>Annonces pour le moteur d'interactions (commentaires, signalements, trace).</summary>
internal static class AnnouncementContent
{
    public const string Module = AnnouncementNotifications.Module;
    public const string Type = "Annonce";

    public static ContentRef Ref(Guid id) => new(Module, Type, id);
}
