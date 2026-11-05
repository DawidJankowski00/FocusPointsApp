using System.Text.Json;
using System.Text.Json.Serialization;
using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Serialization;

/// <summary>Source generator wymagany przez aplikację Android (Release z trimmingiem).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    UseStringEnumConverter = true,
    Converters = [typeof(UtcDateTimeConverter)])]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(UserProfile))]
[JsonSerializable(typeof(TaskItem))]
[JsonSerializable(typeof(SubTaskItem))]
[JsonSerializable(typeof(BlockedTarget))]
[JsonSerializable(typeof(UnlockSession))]
[JsonSerializable(typeof(LedgerEntry))]
public sealed partial class FocusJsonContext : JsonSerializerContext;
