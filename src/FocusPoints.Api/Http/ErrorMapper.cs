using FocusPoints.Api.Data;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using Microsoft.AspNetCore.Http;

namespace FocusPoints.Api.Http;

public static class ErrorMapper
{
    private const string InternalMessage = "Wystąpił nieoczekiwany błąd serwera.";

    public static (int Status, ApiError Error) Map(Exception exception, string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            FocusDomainException domain => (StatusFor(domain.ErrorCode), new ApiError(domain.ErrorCode, domain.Message, correlationId)),
            ConcurrencyConflictException => (
                StatusCodes.Status409Conflict,
                new ApiError(ErrorCodes.ConcurrencyConflict, "Dane zmieniły się w międzyczasie. Spróbuj ponownie.", correlationId)),
            StorageUnavailableException => (
                StatusCodes.Status503ServiceUnavailable,
                new ApiError(ErrorCodes.StorageUnavailable, "Baza danych jest niedostępna. Spróbuj ponownie później.", correlationId)),
            _ => (StatusCodes.Status500InternalServerError, new ApiError(ErrorCodes.InternalError, InternalMessage, correlationId)),
        };
    }

    public static int StatusFor(string errorCode) => errorCode switch
    {
        ErrorCodes.ValidationFailed or ErrorCodes.InvalidJson or ErrorCodes.InvalidTimezone => StatusCodes.Status400BadRequest,
        ErrorCodes.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorCodes.TaskNotFound or ErrorCodes.SubtaskNotFound or ErrorCodes.TargetNotFound => StatusCodes.Status404NotFound,
        ErrorCodes.TaskAlreadyCompleted
            or ErrorCodes.SubtaskAlreadyCompleted
            or ErrorCodes.ProjectHasSubtasks
            or ErrorCodes.InsufficientPoints
            or ErrorCodes.PointDebtActive
            or ErrorCodes.TargetDisabled
            or ErrorCodes.LimitExceeded
            or ErrorCodes.ConcurrencyConflict => StatusCodes.Status409Conflict,
        ErrorCodes.StorageUnavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
