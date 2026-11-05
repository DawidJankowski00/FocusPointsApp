using System.Text.Json;

namespace FocusPoints.Shared.Serialization;

/// <summary>Jedno źródło prawdy formatu JSON dla API, testów i aplikacji mobilnej.</summary>
public static class FocusJson
{
    public static JsonSerializerOptions Options { get; } = FocusJsonContext.Default.Options;
}
