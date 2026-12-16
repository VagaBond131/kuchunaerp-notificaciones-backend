using System.Net.Mail;

namespace Macro.WebApi.Notifications;

public sealed class EmailOptions
{
    public const string Seccion = "Email";

    public bool Enabled { get; set; } = false;

    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string User { get; set; } = "";
    public string Password { get; set; } = "";

    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "KuchunaERP";

    public string AppBaseUrl { get; set; } = "";

    public bool IncluirDetalle { get; set; } = true;

    public int PollMs { get; set; } = 3000;
    public int BatchSize { get; set; } = 10;
    public int MaxIntentos { get; set; } = 5;
    public int TimeoutMs { get; set; } = 20000;

    public int VigenciaHoras { get; set; } = 24;

    public int ArrendamientoMinutos { get; set; } = 5;

    public int PausaConfigMs { get; set; } = 60000;

    public string? Validar()
    {
        if (string.IsNullOrWhiteSpace(Host)) return "Email:Host está vacío.";
        if (Port is < 1 or > 65535) return "Email:Port debe estar entre 1 y 65535.";
        if (!MailAddress.TryCreate(FromAddress, out _)) return "Email:FromAddress no es una dirección válida.";
        if (!string.IsNullOrEmpty(User) && string.IsNullOrEmpty(Password))
            return "Email:User está definido pero Email:Password está vacío (usa user-secrets o la variable Email__Password).";
        if (BatchSize < 1) return "Email:BatchSize debe ser al menos 1.";
        if (MaxIntentos < 1) return "Email:MaxIntentos debe ser al menos 1.";
        if (PollMs < 200) return "Email:PollMs debe ser al menos 200.";
        if (VigenciaHoras < 1) return "Email:VigenciaHoras debe ser al menos 1.";
        if (ArrendamientoMinutos < 1) return "Email:ArrendamientoMinutos debe ser al menos 1.";
        if (!string.IsNullOrWhiteSpace(AppBaseUrl) &&
            !(Uri.TryCreate(AppBaseUrl, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps)))
            return "Email:AppBaseUrl debe ser una URL http(s) absoluta.";
        return null;
    }
}
