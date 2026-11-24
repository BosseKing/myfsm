using FsmHub.Modules.Interactions.Contracts;

namespace FsmHub.Modules.Resources.Application;

/// <summary>Ressources pour le moteur d'interactions (signalements, trace).</summary>
internal static class ResourceContent
{
    public const string Module = ResourceNotifications.Module;
    public const string Type = "Ressource";

    public static ContentRef Ref(Guid id) => new(Module, Type, id);
}
