using System.Text;

namespace Macro.WebApi.Notifications;

public static class EmailTemplate
{
    public static EmailMessage Build(CorreoPendiente c, EmailOptions o)
    {
        var marca = string.IsNullOrWhiteSpace(o.FromName) ? "KuchunaERP" : o.FromName.Trim();
        var titulo = Limpiar(c.Titulo, 150);
        var asunto = $"[{marca}] {titulo}";

        var detalle = o.IncluirDetalle && !string.IsNullOrWhiteSpace(c.Mensaje) ? c.Mensaje!.Trim() : null;
        var cuerpo = detalle ?? $"Tienes una notificación nueva en {marca}. Inicia sesión para ver el detalle.";
        var url = ConstruirUrl(o.AppBaseUrl, c.UrlAccion);
        var nombre = PrimerNombre(c.NombreDestinatario);
        var (etiqueta, color) = Estilo(c.Tipo);

        return new EmailMessage(c.Destinatario, c.NombreDestinatario, asunto,
                                Html(marca, titulo, cuerpo, url, nombre, etiqueta, color),
                                Texto(marca, titulo, cuerpo, url, nombre));
    }

    public static string? ConstruirUrl(string appBaseUrl, string? urlAccion)
    {
        if (string.IsNullOrWhiteSpace(appBaseUrl) || string.IsNullOrWhiteSpace(urlAccion)) return null;
        var ruta = urlAccion.Trim();
        if (!ruta.StartsWith('/') || ruta.StartsWith("//") || ruta.StartsWith("/\\")) return null;
        if (ruta.Any(ch => char.IsControl(ch) || ch == ' ')) return null;

        var completa = appBaseUrl.Trim().TrimEnd('/') + ruta;
        return Uri.TryCreate(completa, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? uri.ToString()
            : null;
    }

    private static string? PrimerNombre(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return null;
        var primero = nombre.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        return primero.Length == 0 ? null : char.ToUpperInvariant(primero[0]) + primero[1..];
    }

    private static (string Etiqueta, string Color) Estilo(string tipo) => tipo?.ToUpperInvariant() switch
    {
        "ALERTA" => ("Alerta", "#b45309"),
        "EXITO" => ("Éxito", "#15803d"),
        "ERROR" => ("Error", "#b91c1c"),
        _ => ("Información", "#1d4ed8"),
    };

    private static string Limpiar(string s, int max)
    {
        var t = (s ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        return t.Length <= max ? t : t[..(max - 1)] + "…";
    }

    private static string E(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    private static string Html(string marca, string titulo, string cuerpo, string? url, string? nombre, string etiqueta, string color)
    {
        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"es\"><head><meta charset=\"utf-8\">")
          .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
          .Append("<title>").Append(E(titulo)).Append("</title></head>")
          .Append("<body style=\"margin:0;padding:0;background:#f3f4f6;font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;color:#111827;\">")
          .Append("<span style=\"display:none;max-height:0;overflow:hidden;opacity:0;\">").Append(E(titulo)).Append("</span>")
          .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f3f4f6;padding:24px 12px;\"><tr><td align=\"center\">")
          .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background:#ffffff;border:1px solid #e5e7eb;border-radius:12px;overflow:hidden;\">")
          .Append("<tr><td style=\"background:#0f172a;padding:18px 28px;color:#ffffff;font-size:18px;font-weight:600;\">").Append(E(marca)).Append("</td></tr>")
          .Append("<tr><td style=\"padding:28px;\">")
          .Append("<p style=\"margin:0 0 6px;font-size:12px;font-weight:700;letter-spacing:.06em;text-transform:uppercase;color:").Append(color).Append(";\">").Append(E(etiqueta)).Append("</p>")
          .Append("<h1 style=\"margin:0 0 16px;font-size:20px;line-height:1.3;color:#111827;\">").Append(E(titulo)).Append("</h1>");
        if (nombre != null)
            sb.Append("<p style=\"margin:0 0 12px;font-size:15px;line-height:1.55;\">Hola ").Append(E(nombre)).Append(",</p>");
        sb.Append("<p style=\"margin:0 0 24px;font-size:15px;line-height:1.55;\">").Append(E(cuerpo).Replace("\n", "<br>")).Append("</p>");
        if (url != null)
        {
            sb.Append("<p style=\"margin:0 0 20px;\"><a href=\"").Append(E(url)).Append("\" style=\"display:inline-block;background:#2563eb;color:#ffffff;text-decoration:none;padding:12px 22px;border-radius:8px;font-weight:600;font-size:14px;\">Abrir en ").Append(E(marca)).Append("</a></p>")
              .Append("<p style=\"margin:0;font-size:12px;color:#6b7280;word-break:break-all;\">Si el botón no funciona, copia este enlace: ").Append(E(url)).Append("</p>");
        }
        sb.Append("</td></tr>")
          .Append("<tr><td style=\"padding:16px 28px;background:#f9fafb;border-top:1px solid #e5e7eb;font-size:12px;color:#6b7280;\">Mensaje automático de ").Append(E(marca)).Append(". Por favor no respondas a este correo.</td></tr>")
          .Append("</table></td></tr></table></body></html>");
        return sb.ToString();
    }

    private static string Texto(string marca, string titulo, string cuerpo, string? url, string? nombre)
    {
        var sb = new StringBuilder();
        if (nombre != null) sb.Append("Hola ").Append(nombre).Append(",\n\n");
        sb.Append(titulo).Append("\n\n").Append(cuerpo).Append("\n\n");
        if (url != null) sb.Append("Abrir en ").Append(marca).Append(": ").Append(url).Append("\n\n");
        sb.Append("—\nMensaje automático de ").Append(marca).Append(". Por favor no respondas a este correo.\n");
        return sb.ToString();
    }
}
