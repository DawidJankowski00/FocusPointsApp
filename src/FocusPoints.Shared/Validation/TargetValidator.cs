using System.Text.RegularExpressions;
using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;

namespace FocusPoints.Shared.Validation;

public static partial class TargetValidator
{
    public static BlockedTarget Create(CreateBlockedTargetRequest request, string userId, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(request);

        var target = new BlockedTarget
        {
            Id = BlockedTarget.NewId(),
            UserId = userId,
            Name = NormalizeName(request.Name),
            AndroidPackageName = NormalizePackage(request.AndroidPackageName),
            Domains = NormalizeDomains(request.Domains),
            CreatedAtUtc = utcNow,
        };

        RequireDestination(target);
        return target;
    }

    public static void ApplyUpdate(BlockedTarget target, UpdateBlockedTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(request);

        var name = request.Name is null ? target.Name : NormalizeName(request.Name);
        var package = request.AndroidPackageName is null ? target.AndroidPackageName : NormalizePackage(request.AndroidPackageName);
        var domains = request.Domains is null ? target.Domains : NormalizeDomains(request.Domains);

        target.Name = name;
        target.AndroidPackageName = package;
        target.Domains = domains;
        target.IsEnabled = request.IsEnabled ?? target.IsEnabled;

        RequireDestination(target);
    }

    public static string NormalizeName(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > FocusConstants.TargetNameMaxLength)
        {
            throw TaskValidator.Invalid($"Nazwa blokady musi mieć od 1 do {FocusConstants.TargetNameMaxLength} znaków.");
        }

        return trimmed;
    }

    public static string? NormalizePackage(string? packageName)
    {
        var trimmed = packageName?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return PackageNameRegex().IsMatch(trimmed)
            ? trimmed
            : throw TaskValidator.Invalid($"Niepoprawna nazwa pakietu Android: {trimmed}");
    }

    public static List<string> NormalizeAllowedPackages(IEnumerable<string> packages)
    {
        var normalized = packages
            .Select(p => NormalizePackage(p) ?? throw TaskValidator.Invalid("Pusta nazwa pakietu Android."))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return normalized.Count <= FocusConstants.MaxAllowedPackages
            ? normalized
            : throw new FocusDomainException(ErrorCodes.LimitExceeded, $"Możesz wybrać najwyżej {FocusConstants.MaxAllowedPackages} aplikacji.");
    }

    public static List<string> NormalizeDomains(IEnumerable<string>? domains)
    {
        var normalized = (domains ?? [])
            .Select(d => NormalizeDomain(d) ?? throw TaskValidator.Invalid($"Niepoprawna domena: {d}"))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return normalized.Count <= FocusConstants.MaxDomainsPerTarget
            ? normalized
            : throw new FocusDomainException(ErrorCodes.LimitExceeded, $"Blokada może mieć najwyżej {FocusConstants.MaxDomainsPerTarget} domen.");
    }

    /// <summary>Zwraca sam host (małe litery, bez protokołu, ścieżki, portu i www.) albo null, gdy wejście jest niepoprawne.</summary>
    public static string? NormalizeDomain(string? input)
    {
        var host = input?.Trim().ToLowerInvariant() ?? string.Empty;

        var scheme = host.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            host = host[(scheme + 3)..];
        }

        var end = host.IndexOfAny(['/', '?', '#']);
        if (end >= 0)
        {
            host = host[..end];
        }

        var port = host.IndexOf(':', StringComparison.Ordinal);
        if (port >= 0)
        {
            host = host[..port];
        }

        host = host.TrimEnd('.');
        if (host.StartsWith("www.", StringComparison.Ordinal))
        {
            host = host[4..];
        }

        return HostRegex().IsMatch(host) ? host : null;
    }

    private static void RequireDestination(BlockedTarget target)
    {
        if (target.AndroidPackageName is null && target.Domains.Count == 0)
        {
            throw TaskValidator.Invalid("Podaj pakiet Android lub co najmniej jedną domenę.");
        }
    }

    [GeneratedRegex(@"^[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+$")]
    private static partial Regex PackageNameRegex();

    [GeneratedRegex(@"^(?!-)[a-z0-9-]{1,63}(?<!-)(\.(?!-)[a-z0-9-]{1,63}(?<!-))+$")]
    private static partial Regex HostRegex();
}
