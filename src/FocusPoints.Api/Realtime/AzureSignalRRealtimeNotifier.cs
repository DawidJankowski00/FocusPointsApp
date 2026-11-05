using System.Text;
using System.Text.Json;
using FocusPoints.Api.Configuration;
using FocusPoints.Shared.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FocusPoints.Api.Realtime;

/// <summary>Powiadomienia przez REST API Azure SignalR Service (tryb Serverless). Klienci dostają token do hubu "focuspoints".</summary>
public sealed class AzureSignalRRealtimeNotifier : IRealtimeNotifier
{
    public const string HttpClientName = "SignalR";
    private const string HubName = "focuspoints";
    private const string StateChangedTarget = "stateChanged";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(1);

    private readonly JsonWebTokenHandler _tokens = new();
    private readonly IHttpClientFactory _httpClients;
    private readonly TimeProvider _timeProvider;
    private readonly string _endpoint;
    private readonly SymmetricSecurityKey _key;

    public AzureSignalRRealtimeNotifier(IOptions<SignalROptions> options, IHttpClientFactory httpClients, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);

        _httpClients = httpClients;
        _timeProvider = timeProvider;
        (_endpoint, var accessKey) = ParseConnectionString(options.Value.ConnectionString);
        _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(accessKey));
    }

    public bool IsEnabled => true;

    public async Task NotifyStateChangedAsync(string userId, CancellationToken ct)
    {
        var url = $"{_endpoint}/api/v1/hubs/{HubName}/users/{Uri.EscapeDataString(userId)}";
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(BuildMessage(now), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", CreateToken(url, null, now));

        using var client = _httpClients.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public NegotiateResponse Negotiate(string userId)
    {
        var url = $"{_endpoint}/client/?hub={HubName}";
        return new NegotiateResponse(true, url, CreateToken(url, userId, _timeProvider.GetUtcNow().UtcDateTime));
    }

    private static string BuildMessage(DateTime serverUtcNow)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("target", StateChangedTarget);
            writer.WriteStartArray("arguments");
            writer.WriteStringValue(serverUtcNow);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private string CreateToken(string audience, string? userId, DateTime now)
    {
        var claims = new Dictionary<string, object>();
        if (userId is not null)
        {
            claims["nameid"] = userId;
        }

        return _tokens.CreateToken(new SecurityTokenDescriptor
        {
            Audience = audience,
            Claims = claims,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + TokenLifetime,
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256),
        });
    }

    private static (string Endpoint, string AccessKey) ParseConnectionString(string? connectionString)
    {
        string? endpoint = null;
        string? accessKey = null;

        foreach (var part in (connectionString ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = part.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                continue;
            }

            var name = part[..separator].Trim();
            var value = part[(separator + 1)..].Trim();
            if (name.Equals("Endpoint", StringComparison.OrdinalIgnoreCase))
            {
                endpoint = value.TrimEnd('/');
            }
            else if (name.Equals("AccessKey", StringComparison.OrdinalIgnoreCase))
            {
                accessKey = value;
            }
        }

        return !string.IsNullOrEmpty(endpoint) && !string.IsNullOrEmpty(accessKey)
            ? (endpoint, accessKey)
            : throw new ArgumentException("SignalR:ConnectionString musi zawierać Endpoint i AccessKey.", nameof(connectionString));
    }
}
