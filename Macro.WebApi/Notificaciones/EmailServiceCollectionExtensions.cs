using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Macro.WebApi.Notifications;

public static class EmailServiceCollectionExtensions
{
    public static IServiceCollection AddCorreoNotificaciones(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.Seccion));
        services.AddSingleton<ICorreoRepositorio, NpgsqlCorreoRepositorio>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddHostedService<EmailWorker>();
        return services;
    }
}
