
using Macro.Entity;
using Macro.Entity.Interface;
using Macro.Repository;
using Macro.Service;
using Macro.Service.Interface;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;
using Macro.WebApi.Notifications;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddScoped<IService, Service>();
builder.Services.AddScoped<IRepository, Repository>();
builder.Services.AddScoped<IFileRepository, FileRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IFileService, FileService>();
builder.Services.AddControllers();
builder.Services.AddNotificationsWorker(builder.Configuration);
builder.Services.AddCorreoNotificaciones(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        builderAction => builderAction.EnableRetryOnFailure()
    ));

var jwtSection = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSection.GetValue<string>("Issuer"),
            ValidAudience = jwtSection.GetValue<string>("Audience"),
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSection.GetValue<string>("Secret")??"")),
            RoleClaimType = ClaimTypes.Role
        };
    });
builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();

var port = Environment.GetEnvironmentVariable("PORT") ?? "4200";
builder.WebHost.UseUrls($"http://localhost:{port}");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUi(options => {
        options.Path = "/openapi";
        options.DocumentPath = "/openapi/v1.json";
    });
}

FFMpegCore.GlobalFFOptions.Configure(options =>
{
    options.BinaryFolder = @"C:\ffmpeg\bin";
});
app.UsePathBase("/MacroService");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
