namespace FocusPoints.Shared.Models;

public sealed class LedgerEntry
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = DocumentTypes.LedgerEntry;
    public LedgerEntryType Type { get; set; }
    public int PointsDelta { get; set; }
    public int BalanceAfter { get; set; }
    public int WeekendBankAfter { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? RelatedId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateOnly LocalDate { get; set; }
    public int Ttl { get; set; } = (int)FocusConstants.LedgerEntryTtl.TotalSeconds;

    public static string NewId() => $"ledger_{Guid.NewGuid():N}";
}
