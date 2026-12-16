using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Options;

namespace Macro.WebApi.Notifications;

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _o;

    public SmtpEmailSender(IOptions<EmailOptions> options) => _o = options.Value;

    public async Task SendAsync(EmailMessage m, CancellationToken ct)
    {
        MailMessage msg;
        try
        {
            msg = new MailMessage
            {
                From = new MailAddress(_o.FromAddress, _o.FromName, Encoding.UTF8),
                Subject = LimpiarEncabezado(m.Subject),
                SubjectEncoding = Encoding.UTF8,
            };
            msg.To.Add(new MailAddress(m.To, m.ToName ?? string.Empty, Encoding.UTF8));
        }
        catch (FormatException ex)
        {
            throw new EmailSendException(EmailErrorKind.Definitivo, "Dirección de correo inválida: " + ex.Message, ex);
        }

        using (msg)
        {
            msg.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(m.Text, Encoding.UTF8, "text/plain"));
            msg.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(m.Html, Encoding.UTF8, "text/html"));
            msg.Headers.Add("Auto-Submitted", "auto-generated");

            using var client = new SmtpClient(_o.Host, _o.Port)
            {
                EnableSsl = _o.EnableSsl,
                Timeout = _o.TimeoutMs,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
            };
            if (!string.IsNullOrEmpty(_o.User))
                client.Credentials = new NetworkCredential(_o.User, _o.Password);

            try
            {
                await client.SendMailAsync(msg, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SmtpFailedRecipientException ex)
            {
                throw Clasificar(ex.StatusCode, ex.Message, ex);
            }
            catch (SmtpException ex)
            {
                throw Clasificar(ex.StatusCode, ex.Message, ex);
            }
            catch (Exception ex) when (ex is IOException or SocketException or TimeoutException or InvalidOperationException)
            {
                throw new EmailSendException(EmailErrorKind.Temporal, "Error de red o de conexión SMTP: " + ex.Message, ex);
            }
        }
    }

    internal static EmailSendException Clasificar(SmtpStatusCode codigo, string mensaje, Exception inner)
    {
        var esConfiguracion =
            codigo is SmtpStatusCode.MustIssueStartTlsFirst or SmtpStatusCode.ClientNotPermitted
            || mensaje.Contains("Authentication", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("authenticate", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("Username and Password not accepted", StringComparison.OrdinalIgnoreCase)
            || mensaje.Contains("5.7.", StringComparison.Ordinal);
        if (esConfiguracion)
            return new EmailSendException(EmailErrorKind.Configuracion, $"SMTP: {codigo}. {mensaje}", inner);

        var esDefinitivo =
            codigo is SmtpStatusCode.MailboxUnavailable or SmtpStatusCode.MailboxNameNotAllowed
                or SmtpStatusCode.UserNotLocalTryAlternatePath or SmtpStatusCode.ExceededStorageAllocation
                or SmtpStatusCode.UserNotLocalWillForward or SmtpStatusCode.SyntaxError
                or SmtpStatusCode.CommandUnrecognized;
        if (esDefinitivo)
            return new EmailSendException(EmailErrorKind.Definitivo, $"SMTP: {codigo}. {mensaje}", inner);

        return new EmailSendException(EmailErrorKind.Temporal, $"SMTP: {codigo}. {mensaje}", inner);
    }

    private static string LimpiarEncabezado(string s) =>
        s.Replace('\r', ' ').Replace('\n', ' ').Trim();
}
