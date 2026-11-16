using System.ComponentModel.DataAnnotations;

namespace FsmHub.Infrastructure.Email;

public sealed class SmtpOptions
{
    public const string Section = "Smtp";

    [Required] public string Host { get; set; } = string.Empty;
    [Range(1, 65535)] public int Port { get; set; } = 587;

    /// <summary>None, Auto, SslOnConnect, StartTls, StartTlsWhenAvailable (MailKit).</summary>
    public string Security { get; set; } = "StartTls";

    public string? Username { get; set; }
    public string? Password { get; set; }

    [Required, EmailAddress] public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "FSM Hub";
}
