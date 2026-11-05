using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FocusPoints.Shared.Serialization;

namespace FocusPoints.Api.Data;

/// <summary>Format FocusJson rozszerzony o typy spoza kontraktu (migawki, tablice zapytań Cosmos). API nie jest przycinane.</summary>
internal static class ApiJson
{
    public static JsonSerializerOptions Storage { get; } = new(FocusJson.Options)
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(FocusJsonContext.Default, new DefaultJsonTypeInfoResolver()),
    };
}
