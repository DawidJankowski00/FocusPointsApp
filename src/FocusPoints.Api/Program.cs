using FocusPoints.Api.Auth;
using FocusPoints.Api.Configuration;
using FocusPoints.Api.Data;
using FocusPoints.Api.Middleware;
using FocusPoints.Api.Realtime;
using FocusPoints.Api.Services;
using FocusPoints.Api.Services.Ai;
using FocusPoints.Shared.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.UseMiddleware<ExceptionHandlingMiddleware>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddFocusOptions(builder.Configuration);
builder.Services.AddFocusStorage(builder.Configuration);
builder.Services.AddSingleton<LocalDevTokenService>();
builder.Services.AddSingleton<EntraIdTokenValidator>();
builder.Services.AddSingleton<IUserContextProvider, UserContextProvider>();
if (string.IsNullOrWhiteSpace(builder.Configuration["SignalR:ConnectionString"]))
{
    builder.Services.AddSingleton<IRealtimeNotifier, NoOpRealtimeNotifier>();
}
else
{
    builder.Services.AddHttpClient(AzureSignalRRealtimeNotifier.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(5));
    builder.Services.AddSingleton<IRealtimeNotifier, AzureSignalRRealtimeNotifier>();
}

builder.Services.AddSingleton<FocusWorkspaceService>();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient(OpenAiCompatibleTaskEstimator.HttpClientName);
builder.Services.AddSingleton<OpenAiCompatibleTaskEstimator>();
builder.Services.AddSingleton<ITaskPointsEstimator, ResilientTaskEstimator>();

await builder.Build().RunAsync().ConfigureAwait(false);
