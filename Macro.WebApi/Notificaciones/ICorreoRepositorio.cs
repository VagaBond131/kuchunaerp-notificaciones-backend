namespace Macro.WebApi.Notifications;

public interface ICorreoRepositorio
{
    Task<IReadOnlyList<CorreoPendiente>> TomarLoteAsync(int lote, int vigenciaHoras, int arrendamientoMinutos, CancellationToken ct);

    Task MarcarEnviadoAsync(Guid id, CancellationToken ct);

    Task MarcarFalloAsync(Guid id, string error, bool definitivo, bool contarIntento, int maxIntentos, CancellationToken ct);
}
