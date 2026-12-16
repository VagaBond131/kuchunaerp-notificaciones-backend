namespace Macro.WebApi.Notifications;

public sealed record CorreoPendiente(
    Guid Id,
    string Destinatario,
    string? NombreDestinatario,
    string Titulo,
    string? Mensaje,
    string? UrlAccion,
    string Tipo,
    string Evento,
    int Intentos,
    DateTime GeneradoEn);
