using System.Text.Json.Serialization;
using Destructor.Api;
using Destructor.Api.Authentication;
using Destructor.Api.Tasks;
using Destructor.Application;
using Destructor.Application.Access;
using Destructor.Domain;
using Destructor.Infrastructure;
using Destructor.Infrastructure.Access;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 64 * 1024;
});
builder.Services.AddSingleton(provider => YandexSettings.Read(provider.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(provider => provider.GetRequiredService<YandexSettings>().Credentials);
builder.Services.AddHttpClient<IIdentityProvider, YandexIdentityProvider>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(10);
    client.MaxResponseContentBufferSize = 64 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddSingleton<ISessionStore, SqliteSessionStore>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("sign-in", limit =>
    {
        limit.PermitLimit = 20;
        limit.Window = TimeSpan.FromMinutes(1);
    });
});
// Opaque device sessions are stored in SQLite. No cookie key ring is needed.
builder.Services.AddWebEncoders();
builder.Services.AddAuthenticationCore(options => options.DefaultScheme = DeviceAuthentication.SchemeName);
new AuthenticationBuilder(builder.Services)
    .AddScheme<AuthenticationSchemeOptions, DeviceAuthentication>(DeviceAuthentication.SchemeName, _ => { });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(provider =>
    provider.GetRequiredService<IHttpContextAccessor>().HttpContext?.Features.Get<AuthenticatedSession>()
    ?? throw new InvalidOperationException("Для работы с задачами нужна подтверждённая сессия."));
builder.Services.AddScoped(provider => provider.GetRequiredService<AuthenticatedSession>().Account);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(provider =>
{
    var file = provider.GetRequiredService<IConfiguration>()["DatabasePath"] ?? "data/destructor.db";
    return new SqliteDatabase(Path.GetFullPath(file, builder.Environment.ContentRootPath));
});
builder.Services.AddScoped<ITaskStore, SqliteTaskStore>();
builder.Services.AddScoped<TaskService>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    var json = options.SerializerOptions;
    json.PropertyNameCaseInsensitive = false;
    json.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    json.NumberHandling = JsonNumberHandling.Strict;
    json.Converters.Add(new SingleNameConverter<TaskList>());
    json.Converters.Add(new SingleNameConverter<TaskIcon>());
    json.Converters.Add(new SingleNameConverter<TaskView>());
    json.Converters.Add(new SingleNameConverter<ClientDevice>());
});
builder.Services.AddTaskApiDescription();

var app = builder.Build();
_ = app.Services.GetRequiredService<YandexSettings>();
app.Services.GetRequiredService<SqliteDatabase>().Initialize();
app.UseApiErrors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", (SqliteDatabase database, IConfiguration config) =>
{
    database.CheckHealth();
    return Results.Ok(new { status = "ok", release = config["Deployment:Release"] });
}).AllowAnonymous().ExcludeFromDescription();
app.MapOpenApi().RequireAuthorization();
app.MapAuthEndpoints();
app.MapTaskEndpoints();
app.Run();

public partial class Program;
