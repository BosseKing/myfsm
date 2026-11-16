using System.Net;

namespace FsmHub.SharedKernel.Abstractions;

/// <summary>Informations sur l'appelant de la requête HTTP courante.</summary>
public interface IUserContext
{
    bool IsAuthenticated { get; }

    /// <summary>Identifiant de l'utilisateur ; lève une exception si non connecté.</summary>
    Guid UserId { get; }

    /// <summary>Identifiant de la session (claim sid) ; null si absent.</summary>
    Guid? SessionId { get; }

    IPAddress? IpAddress { get; }

    string? UserAgent { get; }
}
