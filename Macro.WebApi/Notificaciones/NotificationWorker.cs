using Microsoft.Extensions.Options;
using Npgsql;

namespace Macro.WebApi.Notifications;

public sealed class NotificationWorker : BackgroundService
{
    private readonly NotificationOptions _opt;
    private readonly IConfiguration _config;
    private readonly ILogger<NotificationWorker> _log;

    public NotificationWorker(
        IOptions<NotificationOptions> options,
        IConfiguration config,
        ILogger<NotificationWorker> log)
    {
        _opt = options.Value;
        _config = config;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        if (!_opt.WorkerEnabled)
        {
            _log.LogInformation("Worker de notificaciones apagado (Notifications:WorkerEnabled=false).");
            return;
        }

        FcmSender? fcm;
        try
        {
            fcm = FcmSender.TryCreate(_opt.Firebase, _opt.PushTtlSeconds, _log);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "No se pudo inicializar Firebase (¿JSON de credencial inválido?). Worker NO arrancado.");
            return;
        }

        if (fcm is null)
        {
            _log.LogWarning("Notifications:WorkerEnabled=true pero no hay credencial de Firebase " +
                            "(Notifications:Firebase:CredentialPath / CredentialJson / GOOGLE_APPLICATION_CREDENTIALS). Worker NO arrancado.");
            return;
        }

        var connectionString = _config.GetConnectionString("PostgreSQLConnection")
                               ?? _config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            _log.LogError("No hay cadena de conexión (PostgreSQLConnection / DefaultConnection). Worker NO arrancado.");
            return;
        }

        await using var dataSource = NpgsqlDataSource.Create(connectionString);
        var store = new NotificationQueueStore(dataSource);

        _log.LogInformation(
            "Worker de notificaciones iniciado. Proyecto Firebase: {Proyecto}. Sondeo cada {Ms} ms, lote {Lote}.",
            fcm.ProjectId, _opt.PollIntervalMs, _opt.BatchSize);

        try
        {
            var descartadas = await store.DiscardOldPendingAsync(_opt.DiscardOlderThanHours, stoppingToken);
            if (descartadas > 0)
                _log.LogInformation("{N} fila(s) PENDIENTE de más de {H} h descartadas al iniciar.",
                                    descartadas, _opt.DiscardOlderThanHours);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            _log.LogError(ex, "No se pudieron descartar las filas antiguas; se continúa.");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var procesadas = 0;
            try
            {
                var lote = await store.ClaimBatchAsync(_opt.BatchSize, _opt.ClaimTimeoutSeconds, stoppingToken);
                foreach (var item in lote)
                {
                    stoppingToken.ThrowIfCancellationRequested();
                    try
                    {
                        await ProcessAsync(item, store, fcm, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        _log.LogError(ex, "Error procesando la fila de cola {Id}.", item.Id);
                    }
                }
                procesadas = lote.Count;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error en el ciclo del worker; se reintenta en 5 s.");
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) { break; }
                continue;
            }

            if (procesadas < _opt.BatchSize)
            {
                try { await Task.Delay(_opt.PollIntervalMs, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        _log.LogInformation("Worker de notificaciones detenido.");
    }

    private async Task ProcessAsync(ColaItem item, NotificationQueueStore store, FcmSender fcm, CancellationToken ct)
    {
        var devices = await store.GetActiveTokensAsync(item.UsuarioId, item.EmpresaId, ct);
        if (devices.Count == 0)
        {
            await store.MarkNoDeviceAsync(item.Id, null, ct);
            _log.LogInformation("Cola {Id}: sin dispositivo activo; queda solo la notificación in-app.", item.Id);
            return;
        }

        var notif = await store.GetNotificacionAsync(item.NotificacionId, ct);

        var data = new Dictionary<string, string>
        {
            ["notificacion_id"] = item.NotificacionId.ToString(),
            ["evento"] = item.Evento,
            ["titulo"] = notif?.Titulo ?? "Nueva notificación",
            ["cuerpo"] = _opt.GenericBody
        };
        var url = notif?.UrlAccion;
        if (_opt.IncludeUrlInData && !string.IsNullOrEmpty(url))
            data["url"] = url;

        List<SendOutcome> outcomes;
        try
        {
            outcomes = await fcm.SendAsync(devices, data, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await HandleTransientFailureAsync(item, store, $"Excepción al enviar: {ex.Message}", ct);
            return;
        }

        var invalidos = outcomes.Where(o => o.InvalidToken).Select(o => o.DeviceId).ToArray();
        if (invalidos.Length > 0)
        {
            await store.DeactivateDevicesAsync(invalidos, ct);
            _log.LogWarning("Cola {Id}: {N} token(s) inválido(s) desactivado(s).", item.Id, invalidos.Length);
        }

        var aceptados = outcomes.Where(o => o.Success).Select(o => o.DeviceId).ToArray();
        if (aceptados.Length > 0)
        {
            await store.TouchDevicesAsync(aceptados, ct);
            var fallos = outcomes.Where(o => !o.Success).Select(o => o.Error).ToList();
            var nota = fallos.Count == 0
                ? null
                : $"Aceptado en {aceptados.Length} dispositivo(s); fallaron {fallos.Count} (sin reintento): {string.Join(" | ", fallos)}";
            await store.MarkSentAsync(item.Id, nota, ct);
            _log.LogInformation("Cola {Id}: ENVIADA a {N} dispositivo(s).", item.Id, aceptados.Length);
            return;
        }

        var errores = string.Join(" | ", outcomes.Select(o => o.Error));
        var hayTransitorios = outcomes.Any(o => !o.Success && !o.InvalidToken);
        if (!hayTransitorios)
        {
            await store.MarkNoDeviceAsync(item.Id, $"Todos los tokens eran inválidos: {errores}", ct);
            return;
        }

        await HandleTransientFailureAsync(item, store, errores, ct);
    }

    private async Task HandleTransientFailureAsync(ColaItem item, NotificationQueueStore store, string error, CancellationToken ct)
    {
        if (item.Intentos >= _opt.MaxAttempts)
        {
            await store.MarkFailedAsync(item.Id, $"Agotados {item.Intentos} intentos. Último error: {error}", ct);
            _log.LogError("Cola {Id}: FALLIDA tras {N} intentos. {Error}", item.Id, item.Intentos, error);
            return;
        }

        var espera = Math.Min(
            _opt.RetryBaseSeconds * Math.Pow(2, Math.Max(0, item.Intentos - 1)),
            _opt.RetryMaxSeconds);
        await store.RetryLaterAsync(item.Id, espera, error, ct);
        _log.LogWarning("Cola {Id}: intento {N}/{Max} falló; se reintenta en {S:0} s. {Error}",
                        item.Id, item.Intentos, _opt.MaxAttempts, espera, error);
    }
}
