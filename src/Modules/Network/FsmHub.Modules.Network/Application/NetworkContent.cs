using FsmHub.Modules.Interactions.Contracts;
using FsmHub.Modules.Network.Domain;

namespace FsmHub.Modules.Network.Application;

/// <summary>Contenus du réseau pour le moteur d'interactions : type = nom de la cible (Publication, Profil, Photo, Banniere).</summary>
internal static class NetworkContent
{
    public const string Module = NetworkNotifications.Module;
    public const string PostType = nameof(NetworkReportTarget.Publication);

    public static ContentRef Ref(NetworkReportTarget type, Guid id) => new(Module, type.ToString(), id);
}
