using System.Text.Json.Serialization;

namespace FocusPoints.Shared.Models;

public sealed class UserProfile
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = DocumentTypes.Profile;
    public string? Email { get; set; }
    public string? DisplayName { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public RolloverMode RolloverMode { get; set; } = RolloverMode.DailyReset;
    public int CurrentPoints { get; set; }
    public int WeekendBankPoints { get; set; }
    public bool AllowNegativeBalance { get; set; } = true;

    /// <summary>Android: blokuj wszystkie aplikacje poza AllowedAndroidPackages.</summary>
    public bool BlockAllApps { get; set; }

    public List<string> AllowedAndroidPackages { get; set; } = [];
    public DateOnly? LastDailyResetDate { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    [JsonPropertyName("_etag")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ETag { get; set; }

    public static string IdFor(string userId) => $"profile_{userId}";
}
