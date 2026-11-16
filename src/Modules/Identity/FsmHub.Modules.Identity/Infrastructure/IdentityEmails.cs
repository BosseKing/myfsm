using System.Net;
using FsmHub.Modules.Identity.Application;
using FsmHub.Modules.Identity.Application.Abstractions;
using FsmHub.SharedKernel.Abstractions;
using Microsoft.Extensions.Options;

namespace FsmHub.Modules.Identity.Infrastructure;

internal sealed class IdentityEmails(IEmailQueue queue, IOptions<FrontendOptions> frontend) : IIdentityEmails
{
    public Task SendUniversityVerificationCodeAsync(string to, string firstName, string code, TimeSpan validity) =>
        SendCodeAsync(
            to,
            "FSM Hub — votre code de vérification",
            firstName,
            "Voici votre code pour confirmer votre statut d'étudiant à la Faculté des Sciences de Monastir :",
            code,
            validity);

    public Task SendPasswordResetCodeAsync(string to, string firstName, string code, TimeSpan validity) =>
        SendCodeAsync(
            to,
            "FSM Hub — réinitialisation du mot de passe",
            firstName,
            "Voici votre code pour choisir un nouveau mot de passe. Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.",
            code,
            validity);

    public async Task SendInvitationAsync(string to, string firstName, string token, TimeSpan validity)
    {
        var link = $"{frontend.Value.BaseUrl.TrimEnd('/')}/invitation?token={Uri.EscapeDataString(token)}";
        var name = WebUtility.HtmlEncode(firstName);
        var days = (int)validity.TotalDays;

        await queue.EnqueueAsync(new EmailMessage(
            to,
            "FSM Hub — activez votre compte",
            $"""
             <p>Bonjour {name},</p>
             <p>Un compte FSM Hub a été créé pour vous. Choisissez votre mot de passe en cliquant sur le lien ci-dessous :</p>
             <p><a href="{WebUtility.HtmlEncode(link)}">Activer mon compte</a></p>
             <p>Ce lien est valable {days} jours.</p>
             """,
            $"Bonjour {firstName},\n\nUn compte FSM Hub a été créé pour vous. Choisissez votre mot de passe ici :\n{link}\n\nCe lien est valable {days} jours."));
    }

    private async Task SendCodeAsync(string to, string subject, string firstName, string intro, string code, TimeSpan validity)
    {
        var minutes = (int)validity.TotalMinutes;
        var name = WebUtility.HtmlEncode(firstName);

        await queue.EnqueueAsync(new EmailMessage(
            to,
            subject,
            $"""
             <p>Bonjour {name},</p>
             <p>{WebUtility.HtmlEncode(intro)}</p>
             <p style="font-size:28px;font-weight:bold;letter-spacing:6px">{code}</p>
             <p>Ce code est valable {minutes} minutes.</p>
             """,
            $"Bonjour {firstName},\n\n{intro}\n\n{code}\n\nCe code est valable {minutes} minutes."));
    }
}
