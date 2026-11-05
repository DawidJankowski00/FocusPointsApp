using System.Text.Json;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace FocusPoints.Api.Http;

/// <summary>Wszystkie odpowiedzi HTTP powstają tutaj, zawsze z <see cref="FocusJson.Options"/>.</summary>
public static class ApiResults
{
    public static IActionResult Ok<T>(T value) => Json(value, StatusCodes.Status200OK);

    public static IActionResult Created<T>(T value) => Json(value, StatusCodes.Status201Created);

    public static IActionResult NoContent() => new NoContentResult();

    public static IActionResult Error(ApiError error, int status) => Json(error, status);

    public static async Task<T> ReadBodyAsync<T>(HttpRequest request)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(request);

        T? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<T>(request.Body, FocusJson.Options, request.HttpContext.RequestAborted).ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new FocusDomainException(ErrorCodes.InvalidJson, $"Niepoprawny JSON w treści żądania: {ex.Message}");
        }

        return body ?? throw new FocusDomainException(ErrorCodes.ValidationFailed, "Treść żądania jest wymagana.");
    }

    private static ContentResult Json<T>(T value, int status) => new()
    {
        Content = JsonSerializer.Serialize(value, FocusJson.Options),
        ContentType = "application/json; charset=utf-8",
        StatusCode = status,
    };
}
