using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using System.Text.Json;

namespace Macro.WebApi.Notifications;

public sealed record SendOutcome(Guid DeviceId, bool Success, bool InvalidToken, string? Error);

public sealed class FcmSender
{
    private readonly FirebaseMessaging _messaging;
    private readonly int _ttlSeconds;

    public string ProjectId { get; }

    private FcmSender(FirebaseMessaging messaging, string projectId, int ttlSeconds)
    {
        _messaging = messaging;
        ProjectId = projectId;
        _ttlSeconds = ttlSeconds;
    }

    public static FcmSender? TryCreate(FirebaseCredentialOptions opts, int ttlSeconds, ILogger logger)
    {
        var json = LoadCredentialJson(opts, logger);
        if (json is null) return null;

        string projectId;
        using (var doc = JsonDocument.Parse(json))
        {
            projectId = doc.RootElement.TryGetProperty("project_id", out var p)
                ? p.GetString() ?? "(desconocido)"
                : "(desconocido)";
        }

#pragma warning disable CS0618 // GoogleCredential.FromJson puede figurar como obsoleto en versiones nuevas; sigue funcionando.
        var credential = GoogleCredential.FromJson(json);
#pragma warning restore CS0618

        var app = FirebaseApp.DefaultInstance ?? FirebaseApp.Create(new AppOptions { Credential = credential });
        return new FcmSender(FirebaseMessaging.GetMessaging(app), projectId, ttlSeconds);
    }

    public async Task<List<SendOutcome>> SendAsync(
        IReadOnlyList<DispositivoToken> devices,
        IReadOnlyDictionary<string, string> data,
        CancellationToken ct)
    {
        var messages = devices.Select(d => new Message
        {
            Token = d.Token,
            Data = new Dictionary<string, string>(data),
            Webpush = new WebpushConfig
            {
                Headers = new Dictionary<string, string>
                {
                    ["Urgency"] = "high",
                    ["TTL"] = _ttlSeconds.ToString()
                }
            }
        }).ToList();

        var batch = await _messaging.SendEachAsync(messages, ct);

        var outcomes = new List<SendOutcome>(devices.Count);
        for (var i = 0; i < devices.Count; i++)
        {
            var r = batch.Responses[i];
            if (r.IsSuccess)
            {
                outcomes.Add(new SendOutcome(devices[i].Id, true, false, null));
                continue;
            }

            var ex = r.Exception;
            var code = ex?.MessagingErrorCode;

            var invalid = code is MessagingErrorCode.Unregistered
                               or MessagingErrorCode.SenderIdMismatch
                               or MessagingErrorCode.InvalidArgument;

            var label = code?.ToString() ?? ex?.ErrorCode.ToString() ?? "Unknown";
            outcomes.Add(new SendOutcome(devices[i].Id, false, invalid, $"{label}: {ex?.Message}"));
        }
        return outcomes;
    }

    private static string? LoadCredentialJson(FirebaseCredentialOptions opts, ILogger logger)
    {
        if (!string.IsNullOrWhiteSpace(opts.CredentialJson))
            return opts.CredentialJson;

        var path = !string.IsNullOrWhiteSpace(opts.CredentialPath)
            ? opts.CredentialPath
            : Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");

        if (string.IsNullOrWhiteSpace(path)) return null;

        if (!File.Exists(path))
        {
            logger.LogWarning("El archivo de credencial de Firebase no existe: {Path}", path);
            return null;
        }
        return File.ReadAllText(path);
    }
}
