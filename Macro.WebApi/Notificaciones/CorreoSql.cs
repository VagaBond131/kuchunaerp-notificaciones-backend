namespace Macro.WebApi.Notifications;

public static class CorreoSql
{
    public const string TomarLote = @"
WITH expiradas AS (
    UPDATE notificaciones.cola_correo c
       SET estado = 'EXPIRADO',
           ultimo_error = 'No se envió dentro de la vigencia de ' || @vigencia_horas || ' h.'
     WHERE c.estado IN ('PENDIENTE', 'PROCESANDO')
       AND c.generado_en < now() - make_interval(hours => @vigencia_horas)
    RETURNING c.id
),
candidatas AS (
    SELECT c.id
      FROM notificaciones.cola_correo c
     WHERE c.estado IN ('PENDIENTE', 'PROCESANDO')
       AND c.proximo_intento <= now()
       AND c.generado_en >= now() - make_interval(hours => @vigencia_horas)
     ORDER BY c.proximo_intento, c.generado_en
     LIMIT @lote
       FOR UPDATE SKIP LOCKED
),
tomadas AS (
    UPDATE notificaciones.cola_correo c
       SET estado = 'PROCESANDO',
           proximo_intento = now() + make_interval(mins => @arrendamiento_min)
      FROM candidatas
     WHERE c.id = candidatas.id
    RETURNING c.id, c.notificacion_id, c.usuario_id, c.destinatario, c.evento, c.intentos, c.generado_en
)
SELECT t.id,
       t.destinatario,
       NULLIF(btrim(p.nombres), '')   AS nombre,
       n.titulo,
       n.mensaje,
       n.url_accion,
       n.tipo,
       t.evento,
       t.intentos,
       t.generado_en
  FROM tomadas t
  JOIN seguridad.notificaciones_usuario n ON n.id = t.notificacion_id
  LEFT JOIN seguridad.usuarios u ON u.id = t.usuario_id
  LEFT JOIN maestros.terceros p ON p.id = u.persona_id AND p.empresa_id = u.empresa_id
 ORDER BY t.generado_en;";

    public const string MarcarEnviado = @"
UPDATE notificaciones.cola_correo
   SET estado = 'ENVIADO',
       enviado_en = clock_timestamp(),
       intentos = intentos + 1,
       ultimo_error = NULL
 WHERE id = @id
   AND estado IN ('PENDIENTE', 'PROCESANDO');";

    public const string MarcarFallo = @"
UPDATE notificaciones.cola_correo c
   SET intentos = c.intentos + @suma,
       ultimo_error = left(@error, 1000),
       estado = CASE WHEN @definitivo OR c.intentos + @suma >= @max THEN 'FALLIDO' ELSE 'PENDIENTE' END,
       proximo_intento = CASE
            WHEN @definitivo OR c.intentos + @suma >= @max THEN c.proximo_intento
            WHEN @suma = 0 THEN now() + interval '1 minute'
            ELSE now() + make_interval(mins => power(2, c.intentos + @suma)::int)
       END
 WHERE c.id = @id
   AND c.estado IN ('PENDIENTE', 'PROCESANDO');";
}
