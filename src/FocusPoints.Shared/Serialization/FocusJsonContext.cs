using System.Text.Json;
using System.Text.Json.Serialization;
using FocusPoints.Shared.Contracts;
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
[JsonSerializable(typeof(DevLoginRequest))]
[JsonSerializable(typeof(CreateTaskRequest))]
[JsonSerializable(typeof(UpdateTaskRequest))]
[JsonSerializable(typeof(TaskEstimationRequest))]
[JsonSerializable(typeof(CreateBlockedTargetRequest))]
[JsonSerializable(typeof(UpdateBlockedTargetRequest))]
[JsonSerializable(typeof(PurchaseUnlockRequest))]
[JsonSerializable(typeof(UpdateSettingsRequest))]
[JsonSerializable(typeof(UserStateResponse))]
[JsonSerializable(typeof(ActionResponse))]
[JsonSerializable(typeof(TaskEstimationResult))]
[JsonSerializable(typeof(DevLoginResponse))]
[JsonSerializable(typeof(HistoryResponse))]
[JsonSerializable(typeof(HealthResponse))]
[JsonSerializable(typeof(NegotiateResponse))]
[JsonSerializable(typeof(ApiError))]
public sealed partial class FocusJsonContext : JsonSerializerContext;
