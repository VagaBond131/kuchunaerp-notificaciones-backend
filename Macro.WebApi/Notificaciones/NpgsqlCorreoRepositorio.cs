using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Macro.WebApi.Notifications;

public sealed class NpgsqlCorreoRepositorio : ICorreoRepositorio, IDisposable
{
    private readonly NpgsqlDataSource _ds;

    public NpgsqlCorreoRepositorio(IConfiguration configuration)
    {
        var cs = configuration.GetConnectionString("DefaultConnection")
                 ?? throw new InvalidOperationException("Falta ConnectionStrings:DefaultConnection.");
        _ds = NpgsqlDataSource.Create(cs);
    }

    public async Task<IReadOnlyList<CorreoPendiente>> TomarLoteAsync(
        int lote, int vigenciaHoras, int arrendamientoMinutos, CancellationToken ct)
    {
        await using var cmd = _ds.CreateCommand(CorreoSql.TomarLote);
        cmd.Parameters.AddWithValue("lote", lote);
        cmd.Parameters.AddWithValue("vigencia_horas", vigenciaHoras);
        cmd.Parameters.AddWithValue("arrendamiento_min", arrendamientoMinutos);

        var resultado = new List<CorreoPendiente>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            resultado.Add(new CorreoPendiente(
                Id: reader.GetGuid(0),
                Destinatario: reader.GetString(1),
                NombreDestinatario: reader.IsDBNull(2) ? null : reader.GetString(2),
                Titulo: reader.GetString(3),
                Mensaje: reader.IsDBNull(4) ? null : reader.GetString(4),
                UrlAccion: reader.IsDBNull(5) ? null : reader.GetString(5),
                Tipo: reader.GetString(6),
                Evento: reader.GetString(7),
                Intentos: reader.GetInt32(8),
                GeneradoEn: reader.GetDateTime(9)));
        }
        return resultado;
    }

    public async Task MarcarEnviadoAsync(Guid id, CancellationToken ct)
    {
        await using var cmd = _ds.CreateCommand(CorreoSql.MarcarEnviado);
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task MarcarFalloAsync(
        Guid id, string error, bool definitivo, bool contarIntento, int maxIntentos, CancellationToken ct)
    {
        await using var cmd = _ds.CreateCommand(CorreoSql.MarcarFallo);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("error", error);
        cmd.Parameters.AddWithValue("definitivo", definitivo);
        cmd.Parameters.AddWithValue("suma", contarIntento ? 1 : 0);
        cmd.Parameters.AddWithValue("max", maxIntentos);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public void Dispose() => _ds.Dispose();
}
