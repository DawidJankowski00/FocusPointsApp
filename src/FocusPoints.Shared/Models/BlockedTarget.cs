namespace FocusPoints.Shared.Models;

public sealed class BlockedTarget
{
    public string Id { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = DocumentTypes.BlockedTarget;
    public string Name { get; set; } = string.Empty;
    public string? AndroidPackageName { get; set; }
    public List<string> Domains { get; set; } = [];
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }

    public static string NewId() => $"target_{Guid.NewGuid():N}";
}
