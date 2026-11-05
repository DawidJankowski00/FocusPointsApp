namespace FocusPoints.Shared.Models;

public sealed class UnlockSession
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = DocumentTypes.UnlockSession;
    public string TargetId { get; set; } = string.Empty;
    public int MinutesPurchased { get; set; }
    public int PointsSpent { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>Sekundy od teraz do ExpiresAtUtc + 7 dni (TTL dokumentu w Cosmos DB).</summary>
    public int Ttl { get; set; }

    public static string NewId() => $"unlock_{Guid.NewGuid():N}";

    public void RefreshTtl(DateTime utcNow) =>
        Ttl = (int)(ExpiresAtUtc + FocusConstants.UnlockSessionTtlAfterExpiry - utcNow).TotalSeconds;
}
