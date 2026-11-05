using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Serialization;

namespace FocusPoints.Mobile.Core.Services;

/// <summary>
/// Klient 1:1 z docs/API-CONTRACT.md. Każda odpowiedź ze stanem trafia od razu do SQLite i RAM,
/// więc po mutacji nie potrzeba osobnego GET /state.
/// </summary>
public sealed class FocusMobileApiClient(
    HttpClient http,
    LocalCacheDatabase cache,
    InMemoryBlockState blockState,
    TimeProvider timeProvider,
    string defaultApiBaseUrl)
{
    private const string NetworkMessage = "Brak połączenia z serwerem FocusPoints. Sprawdź czy API działa.";
    private const string ServerTimeZone = "UTC";

    /// <summary>Identyfikator strefy urządzenia; na Androidzie to nazwa IANA.</summary>
    public Func<string> DeviceTimeZoneId { get; init; } = () => TimeZoneInfo.Local.Id;

    public async Task<string> GetApiBaseUrlAsync()
    {
        var settings = await cache.GetSettingsAsync().ConfigureAwait(false);
        return settings?.ApiBaseUrl ?? defaultApiBaseUrl;
    }

    public Task SetApiBaseUrlAsync(string apiBaseUrl) =>
        cache.SaveSettingsAsync(new MobileApiSettings(apiBaseUrl.Trim().TrimEnd('/')));

    public async Task<MobileAuthSession?> GetValidSessionAsync()
    {
        var session = await cache.GetSessionAsync().ConfigureAwait(false);
        return session is not null && session.ExpiresAtUtc > timeProvider.GetUtcNow().UtcDateTime ? session : null;
    }

    public Task<HealthResponse> CheckHealthAsync() => SendAsync<HealthResponse>(HttpMethod.Get, "/health", null, authenticated: false);

    public async Task LoginLocalDevAsync(string email, string? displayName = null)
    {
        var login = await SendAsync<DevLoginResponse>(HttpMethod.Post, "/dev/login", new DevLoginRequest(email.Trim(), displayName), authenticated: false).ConfigureAwait(false);
        await cache.SaveSessionAsync(new MobileAuthSession(login.Token, login.UserId, login.Email, login.ExpiresAtUtc, "LocalDev")).ConfigureAwait(false);

        var state = await GetStateAsync().ConfigureAwait(false);

        // Nowy profil ma strefę UTC: pierwsze logowanie ustawia strefę telefonu.
        var deviceTimeZone = DeviceTimeZoneId();
        if (state.Profile.TimeZoneId == ServerTimeZone && deviceTimeZone != ServerTimeZone)
        {
            await UpdateSettingsAsync(new UpdateSettingsRequest(null, deviceTimeZone, null)).ConfigureAwait(false);
        }
    }

    public Task LogoutAsync() => cache.ClearAccountAsync();

    public async Task<UserStateResponse> GetStateAsync()
    {
        var state = await SendAsync<UserStateResponse>(HttpMethod.Get, "/state", null).ConfigureAwait(false);
        await ApplyStateAsync(state).ConfigureAwait(false);
        return state;
    }

    public Task<HistoryResponse> GetHistoryAsync(int days = 7) => SendAsync<HistoryResponse>(HttpMethod.Get, $"/history?days={days}", null);

    public Task<ActionResponse> UpdateSettingsAsync(UpdateSettingsRequest request) => MutateAsync(HttpMethod.Put, "/settings", request);

    public Task<ActionResponse> CreateTaskAsync(CreateTaskRequest request) => MutateAsync(HttpMethod.Post, "/tasks", request);

    public Task<ActionResponse> UpdateTaskAsync(string id, UpdateTaskRequest request) => MutateAsync(HttpMethod.Patch, $"/tasks/{Uri.EscapeDataString(id)}", request);

    public Task<ActionResponse> DeleteTaskAsync(string id) => MutateAsync(HttpMethod.Delete, $"/tasks/{Uri.EscapeDataString(id)}", null);

    public Task<ActionResponse> CompleteTaskAsync(string id) => MutateAsync(HttpMethod.Post, $"/tasks/{Uri.EscapeDataString(id)}/complete", null);

    public Task<ActionResponse> CompleteSubtaskAsync(string taskId, string subtaskId) =>
        MutateAsync(HttpMethod.Post, $"/tasks/{Uri.EscapeDataString(taskId)}/subtasks/{Uri.EscapeDataString(subtaskId)}/complete", null);

    public Task<TaskEstimationResult> EstimateTaskAsync(TaskEstimationRequest request) =>
        SendAsync<TaskEstimationResult>(HttpMethod.Post, "/tasks/estimate", request);

    public Task<ActionResponse> CreateTargetAsync(CreateBlockedTargetRequest request) => MutateAsync(HttpMethod.Post, "/targets", request);

    public Task<ActionResponse> UpdateTargetAsync(string id, UpdateBlockedTargetRequest request) => MutateAsync(HttpMethod.Patch, $"/targets/{Uri.EscapeDataString(id)}", request);

    public Task<ActionResponse> DeleteTargetAsync(string id) => MutateAsync(HttpMethod.Delete, $"/targets/{Uri.EscapeDataString(id)}", null);

    public Task<ActionResponse> PurchaseUnlockAsync(string targetId, int minutes) =>
        MutateAsync(HttpMethod.Post, "/unlocks/purchase", new PurchaseUnlockRequest(targetId, minutes));

    public Task<NegotiateResponse> NegotiateRealtimeAsync() => SendAsync<NegotiateResponse>(HttpMethod.Post, "/negotiate", null);

    private async Task<ActionResponse> MutateAsync(HttpMethod method, string path, object? body)
    {
        var response = await SendAsync<ActionResponse>(method, path, body).ConfigureAwait(false);
        await ApplyStateAsync(response.State).ConfigureAwait(false);
        return response;
    }

    private async Task ApplyStateAsync(UserStateResponse state)
    {
        blockState.UpdateFromState(state);
        await cache.SaveStateAsync(state, blockState.ServerClockOffset).ConfigureAwait(false);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, bool authenticated = true)
    {
        var baseUrl = await GetApiBaseUrlAsync().ConfigureAwait(false);
        using var request = new HttpRequestMessage(method, $"{baseUrl}{path}");

        if (body is not null)
        {
            var json = JsonSerializer.Serialize(body, body.GetType(), FocusJson.Options);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        if (authenticated && await GetValidSessionAsync().ConfigureAwait(false) is { } session)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // AndroidMessageHandler zgłasza też WebException i wyjątki Javy, a brak odpowiedzi to zawsze błąd sieci.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            throw new MobileApiException(NetworkMessage, exception);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                return JsonSerializer.Deserialize<T>(text, FocusJson.Options)
                    ?? throw new MobileApiException(ErrorCodes.InternalError, "Serwer zwrócił pustą odpowiedź.");
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized && authenticated)
            {
                await cache.ClearAccountAsync().ConfigureAwait(false);
                throw new MobileApiException(ErrorCodes.Unauthenticated, "Sesja wygasła. Zaloguj się ponownie.");
            }

            throw ToException(text, response.StatusCode);
        }
    }

    private static MobileApiException ToException(string text, HttpStatusCode status)
    {
        try
        {
            if (JsonSerializer.Deserialize<ApiError>(text, FocusJson.Options) is { ErrorCode: not null } error)
            {
                return new MobileApiException(error.ErrorCode, error.Message);
            }
        }
        catch (JsonException)
        {
            // Odpowiedź spoza API, np. strona błędu z bramy.
        }

        return new MobileApiException(ErrorCodes.InternalError, $"Serwer zwrócił błąd {(int)status}.");
    }
}
