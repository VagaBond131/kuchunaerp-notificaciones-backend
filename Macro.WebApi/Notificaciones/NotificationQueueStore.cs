using Npgsql;

namespace Macro.WebApi.Notifications;

public sealed record ColaItem(
    Guid Id, Guid NotificacionId, Guid UsuarioId, Guid EmpresaId,
    string Evento, Guid? OrigenId, int Intentos);

public sealed record DispositivoToken(Guid Id, string Token);

public sealed record NotificacionDatos(string Titulo, string? UrlAccion);

public sealed class NotificationQueueStore
{
    private readonly NpgsqlDataSource _db;

    public NotificationQueueStore(NpgsqlDataSource db) => _db = db;

    public async Task<int> DiscardOldPendingAsync(int hours, CancellationToken ct)
    {
        const string sql = @"
            UPDATE notificaciones.cola_envio
               SET estado = 'FALLIDA',
                   ultimo_error = 'Descartada al iniciar el worker: demasiado antigua.'
             WHERE estado = 'PENDIENTE'
               AND generado_en < now() - make_interval(hours => @horas)";
        await using var cmd = _db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("horas", hours);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<List<ColaItem>> ClaimBatchAsync(int batchSize, int claimTimeoutSeconds, CancellationToken ct)
    {
        const string sql = @"
            WITH tomadas AS (
                SELECT id
                  FROM notificaciones.cola_envio
                 WHERE estado IN ('PENDIENTE', 'PROCESANDO')
                   AND proximo_intento <= now()
                 ORDER BY proximo_intento
                 LIMIT @lote
                 FOR UPDATE SKIP LOCKED)
            UPDATE notificaciones.cola_envio c
               SET estado = 'PROCESANDO',
                   intentos = c.intentos + 1,
                   proximo_intento = now() + make_interval(secs => @plazo)
              FROM tomadas t
             WHERE c.id = t.id
         RETURNING c.id, c.notificacion_id, c.usuario_id, c.empresa_id, c.evento, c.origen_id, c.intentos";

        await using var cmd = _db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("lote", batchSize);
        cmd.Parameters.AddWithValue("plazo", (double)claimTimeoutSeconds);

        var items = new List<ColaItem>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            items.Add(new ColaItem(
                r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetGuid(3),
                r.GetString(4),
                r.IsDBNull(5) ? null : r.GetGuid(5),
                r.GetInt32(6)));
        }
        return items;
    }

    public async Task<NotificacionDatos?> GetNotificacionAsync(Guid notificacionId, CancellationToken ct)
    {
        await using var cmd = _db.CreateCommand(
            "SELECT titulo, url_accion FROM seguridad.notificaciones_usuario WHERE id = @id");
        cmd.Parameters.AddWithValue("id", notificacionId);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;
        return new NotificacionDatos(
            r.IsDBNull(0) ? "Nueva notificación" : r.GetString(0),
            r.IsDBNull(1) ? null : r.GetString(1));
    }

    public async Task<List<DispositivoToken>> GetActiveTokensAsync(Guid usuarioId, Guid empresaId, CancellationToken ct)
    {
        const string sql = @"
            SELECT id, token
              FROM notificaciones.dispositivos
             WHERE usuario_id = @usuario AND empresa_id = @empresa AND activo
             ORDER BY ultimo_uso DESC NULLS LAST";
        await using var cmd = _db.CreateCommand(sql);
        cmd.Parameters.AddWithValue("usuario", usuarioId);
        cmd.Parameters.AddWithValue("empresa", empresaId);

        var list = new List<DispositivoToken>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(new DispositivoToken(r.GetGuid(0), r.GetString(1)));
        return list;
    }


    public Task MarkNoDeviceAsync(Guid id, string? note, CancellationToken ct) =>
        ExecAsync(@"UPDATE notificaciones.cola_envio
                       SET estado = 'SIN_DISPOSITIVO', ultimo_error = @nota
                     WHERE id = @id", ct,
                  ("id", id), ("nota", Trunc(note)));

    public Task MarkSentAsync(Guid id, string? note, CancellationToken ct) =>
        ExecAsync(@"UPDATE notificaciones.cola_envio
                       SET estado = 'ENVIADA', enviado_en = clock_timestamp(), ultimo_error = @nota
                     WHERE id = @id", ct,
                  ("id", id), ("nota", Trunc(note)));

    public Task RetryLaterAsync(Guid id, double delaySeconds, string error, CancellationToken ct) =>
        ExecAsync(@"UPDATE notificaciones.cola_envio
                       SET estado = 'PENDIENTE',
                           proximo_intento = now() + make_interval(secs => @espera),
                           ultimo_error = @error
                     WHERE id = @id", ct,
                  ("id", id), ("espera", delaySeconds), ("error", Trunc(error)));

    public Task MarkFailedAsync(Guid id, string error, CancellationToken ct) =>
        ExecAsync(@"UPDATE notificaciones.cola_envio
                       SET estado = 'FALLIDA', ultimo_error = @error
                     WHERE id = @id", ct,
                  ("id", id), ("error", Trunc(error)));

    public Task DeactivateDevicesAsync(Guid[] deviceIds, CancellationToken ct) =>
        ExecAsync(@"UPDATE notificaciones.dispositivos
                       SET activo = false, updated_at = now()
                     WHERE id = ANY(@ids)", ct,
                  ("ids", deviceIds));

    public Task TouchDevicesAsync(Guid[] deviceIds, CancellationToken ct) =>
        ExecAsync(@"UPDATE notificaciones.dispositivos
                       SET ultimo_uso = now()
                     WHERE id = ANY(@ids)", ct,
                  ("ids", deviceIds));


    private async Task ExecAsync(string sql, CancellationToken ct, params (string Name, object? Value)[] args)
    {
        await using var cmd = _db.CreateCommand(sql);
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static string? Trunc(string? s, int max = 500) =>
        s is null ? null : (s.Length <= max ? s : s[..max]);
}
