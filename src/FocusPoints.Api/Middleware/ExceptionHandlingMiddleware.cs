using System.Text.Json;
using FocusPoints.Api.Http;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Logging;

namespace FocusPoints.Api.Middleware;

/// <summary>Zamienia każdy wyjątek na ApiError z CorrelationId. Klient nigdy nie dostaje stack trace.</summary>
public sealed partial class ExceptionHandlingMiddleware(ILogger<ExceptionHandlingMiddleware> logger) : IFunctionsWorkerMiddleware
{
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        try
        {
            await next(context).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Granica procesu: każdy wyjątek ma stać się odpowiedzią HTTP.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            var (status, error) = ErrorMapper.Map(exception, context.InvocationId);

            if (exception is FocusDomainException)
            {
                LogDomainError(logger, error.ErrorCode, error.Message, context.InvocationId);
            }
            else
            {
                LogUnhandled(logger, exception, error.ErrorCode, context.InvocationId);
            }

            var httpContext = context.GetHttpContext();
            if (httpContext is { Response.HasStarted: false })
            {
                httpContext.Response.StatusCode = status;
                httpContext.Response.ContentType = "application/json; charset=utf-8";
                await httpContext.Response
                    .WriteAsync(JsonSerializer.Serialize(error, FocusJson.Options), httpContext.RequestAborted)
                    .ConfigureAwait(false);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Błąd domenowy {ErrorCode}: {ErrorMessage} (CorrelationId={CorrelationId})")]
    private static partial void LogDomainError(ILogger logger, string errorCode, string errorMessage, string correlationId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Nieobsłużony wyjątek {ErrorCode} (CorrelationId={CorrelationId})")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string errorCode, string correlationId);
}
