using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Macro.WebApi.Notifications;

public readonly record struct LoteResultado(int Tomados, int Enviados, bool Pausa);

public sealed class EmailWorker : BackgroundService
{
    private readonly ICorreoRepositorio _repo;
    private readonly IEmailSender _sender;
    private readonly EmailOptions _o;
    private readonly ILogger<EmailWorker> _log;

    public EmailWorker(ICorreoRepositorio repo, IEmailSender sender, IOptions<EmailOptions> options, ILogger<EmailWorker> log)
    {
        _repo = repo;
        _sender = sender;
        _o = options.Value;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_o.Enabled)
        {
            _log.LogInformation("Worker de correo deshabilitado (Email:Enabled = false).");
            return;
        }

        var problema = _o.Validar();
        if (problema is not null)
        {
            _log.LogError("Worker de correo NO iniciado: {Problema}", problema);
            return;
        }

        _log.LogInformation(
            "Worker de correo iniciado. SMTP {Host}:{Port} (SSL: {Ssl}). Sondeo cada {Poll} ms, lote {Lote}.",
            _o.Host, _o.Port, _o.EnableSsl, _o.PollMs, _o.BatchSize);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var r = await ProcesarLoteAsync(ct);
                if (r.Pausa) await Task.Delay(_o.PausaConfigMs, ct);
                else if (r.Tomados == 0) await Task.Delay(_o.PollMs, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Worker de correo: error inesperado; se reintenta en {Espera} ms.", _o.PollMs * 5);
                try { await Task.Delay(_o.PollMs * 5, ct); }
                catch (OperationCanceledException) { break; }
            }
        }

        _log.LogInformation("Worker de correo detenido.");
    }

    public async Task<LoteResultado> ProcesarLoteAsync(CancellationToken ct)
    {
        var lote = await _repo.TomarLoteAsync(_o.BatchSize, _o.VigenciaHoras, _o.ArrendamientoMinutos, ct);
        int enviados = 0;
        bool pausa = false;

        foreach (var c in lote)
        {
            if (pausa)
            {
                await _repo.MarcarFalloAsync(c.Id, "Liberado: el lote se pausó por un error de configuración SMTP.",
                                             definitivo: false, contarIntento: false, _o.MaxIntentos, ct);
                continue;
            }

            try
            {
                var mensaje = EmailTemplate.Build(c, _o);
                await _sender.SendAsync(mensaje, ct);
                await _repo.MarcarEnviadoAsync(c.Id, ct);
                enviados++;
                _log.LogInformation("Correo {Id}: ENVIADO a {Destino} ({Evento}).", c.Id, Enmascarar(c.Destinatario), c.Evento);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (EmailSendException ex) when (ex.Tipo == EmailErrorKind.Configuracion)
            {
                _log.LogError("Correo {Id}: error de configuración SMTP ({Mensaje}). Se pausa el envío {Pausa} ms; revisa Email:User, Email:Password y Email:EnableSsl.",
                              c.Id, ex.Message, _o.PausaConfigMs);
                await _repo.MarcarFalloAsync(c.Id, ex.Message, definitivo: false, contarIntento: false, _o.MaxIntentos, ct);
                pausa = true;
            }
            catch (EmailSendException ex)
            {
                var definitivo = ex.Tipo == EmailErrorKind.Definitivo;
                _log.LogWarning("Correo {Id}: {Resultado} para {Destino}: {Mensaje}",
                                c.Id, definitivo ? "FALLIDO (definitivo)" : "falló, se reintentará", Enmascarar(c.Destinatario), ex.Message);
                await _repo.MarcarFalloAsync(c.Id, ex.Message, definitivo, contarIntento: true, _o.MaxIntentos, ct);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Correo {Id}: error inesperado al enviar; se reintentará.", c.Id);
                await _repo.MarcarFalloAsync(c.Id, ex.Message, definitivo: false, contarIntento: true, _o.MaxIntentos, ct);
            }
        }

        return new LoteResultado(lote.Count, enviados, pausa);
    }

    internal static string Enmascarar(string correo)
    {
        var i = correo.IndexOf('@');
        return i <= 0 ? "***" : correo[0] + "***" + correo[i..];
    }
}
