using FocusPoints.Api.Configuration;
using FocusPoints.Api.Middleware;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.UseMiddleware<ExceptionHandlingMiddleware>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddFocusOptions(builder.Configuration);

await builder.Build().RunAsync().ConfigureAwait(false);
