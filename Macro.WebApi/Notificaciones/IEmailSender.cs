namespace Macro.WebApi.Notifications;

public sealed record EmailMessage(string To, string? ToName, string Subject, string Html, string Text);

public enum EmailErrorKind
{
    Temporal,

    Definitivo,

    Configuracion,
}

public sealed class EmailSendException : Exception
{
    public EmailErrorKind Tipo { get; }

    public EmailSendException(EmailErrorKind tipo, string message, Exception? inner = null)
        : base(message, inner) => Tipo = tipo;
}

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct);
}
