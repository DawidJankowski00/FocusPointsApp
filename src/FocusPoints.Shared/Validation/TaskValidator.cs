using FocusPoints.Shared.Errors;

namespace FocusPoints.Shared.Validation;

public static class TaskValidator
{
    public static string NormalizeTitle(string? title, string label = "Tytuł")
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > FocusConstants.TitleMaxLength)
        {
            throw Invalid($"{label} musi mieć od 1 do {FocusConstants.TitleMaxLength} znaków.");
        }

        return trimmed;
    }

    public static string? NormalizeDescription(string? description)
    {
        var trimmed = description?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > FocusConstants.DescriptionMaxLength)
        {
            throw Invalid($"Opis może mieć najwyżej {FocusConstants.DescriptionMaxLength} znaków.");
        }

        return trimmed;
    }

    public static void ValidatePenalty(int? penaltyPoints)
    {
        if (penaltyPoints is < FocusConstants.PenaltyPointsMin or > FocusConstants.PenaltyPointsMax)
        {
            throw Invalid($"Kara musi wynosić od {FocusConstants.PenaltyPointsMin} do {FocusConstants.PenaltyPointsMax} punktów.");
        }
    }

    public static FocusDomainException Invalid(string message) =>
        new(ErrorCodes.ValidationFailed, message);
}
