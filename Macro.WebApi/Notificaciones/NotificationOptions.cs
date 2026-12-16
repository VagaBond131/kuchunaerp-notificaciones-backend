namespace Macro.WebApi.Notifications;

public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    public bool WorkerEnabled { get; set; } = false;

    public int PollIntervalMs { get; set; } = 2000;

    public int BatchSize { get; set; } = 20;

    public int ClaimTimeoutSeconds { get; set; } = 60;

    public int MaxAttempts { get; set; } = 5;

    public int RetryBaseSeconds { get; set; } = 10;
    public int RetryMaxSeconds { get; set; } = 600;

    public int DiscardOlderThanHours { get; set; } = 24;

    public int PushTtlSeconds { get; set; } = 3600;

    public bool IncludeUrlInData { get; set; } = false;

    public string GenericBody { get; set; } = "Abre KuchunaERP para ver el detalle.";

    public FirebaseCredentialOptions Firebase { get; set; } = new();
}

public sealed class FirebaseCredentialOptions
{
    public string? CredentialPath { get; set; }

    public string? CredentialJson { get; set; }
}
