using FocusPoints.Shared.Contracts;

namespace FocusPoints.Mobile.Core.Services;

public sealed record TargetPreset(string Name, string AndroidPackageName, IReadOnlyList<string> Domains)
{
    public CreateBlockedTargetRequest ToRequest() => new(Name, AndroidPackageName, [.. Domains]);
}

public static class TargetPresets
{
    /// <summary>Cel współdzielony z Chrome: preset blokuje aplikację na telefonie i strony w przeglądarce.</summary>
    public static IReadOnlyList<TargetPreset> All { get; } =
    [
        new("YouTube", "com.google.android.youtube", ["youtube.com", "youtu.be"]),
        new("X", "com.twitter.android", ["x.com", "twitter.com"]),
        new("Facebook", "com.facebook.katana", ["facebook.com", "fb.com"]),
        new("Instagram", "com.instagram.android", ["instagram.com"]),
        new("TikTok", "com.zhiliaoapp.musically", ["tiktok.com"]),
        new("Reddit", "com.reddit.frontpage", ["reddit.com"]),
    ];
}
