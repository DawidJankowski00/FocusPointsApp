using FocusPoints.Shared.Contracts;
using FocusPoints.Shared.Domain;
using FocusPoints.Shared.Errors;
using FocusPoints.Shared.Models;
using FocusPoints.Shared.Time;
using FocusPoints.Shared.Validation;

namespace FocusPoints.Api.Services;

/// <summary>Mutacje agregatu niezwiązane z saldem punktów (te są w PointsLedgerService).</summary>
public static partial class WorkspaceMutations
{
    public static FocusWorkspaceService.Mutation UpdateSettings(UpdateSettingsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.TimeZoneId is not null && !TimeZoneResolver.TryResolve(request.TimeZoneId, out _))
        {
            throw new FocusDomainException(ErrorCodes.InvalidTimezone, $"Nieznana strefa czasowa: {request.TimeZoneId}");
        }

        // Walidacja przed mutacją: błąd nie może zostawić częściowo zmienionego profilu.
        var allowedPackages = request.AllowedAndroidPackages is null ? null : TargetValidator.NormalizeAllowedPackages(request.AllowedAndroidPackages);

        return (aggregate, _) =>
        {
            var profile = aggregate.Profile;
            profile.BlockAllApps = request.BlockAllApps ?? profile.BlockAllApps;
            profile.AllowedAndroidPackages = allowedPackages ?? profile.AllowedAndroidPackages;
            profile.TimeZoneId = request.TimeZoneId ?? profile.TimeZoneId;
            profile.RolloverMode = request.RolloverMode ?? profile.RolloverMode;
            profile.AllowNegativeBalance = request.AllowNegativeBalance ?? profile.AllowNegativeBalance;
            return new DomainResult { ProfileChanged = true, Message = "Zapisano ustawienia." };
        };
    }
}
