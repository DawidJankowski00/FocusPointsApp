using System.ComponentModel.DataAnnotations;

namespace FocusPoints.Api.Configuration;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";
    public const string Cosmos = "Cosmos";
    public const string InMemory = "InMemory";

    [Required]
    [RegularExpression("^(Cosmos|InMemory)$", ErrorMessage = "Storage:Provider musi mieć wartość Cosmos albo InMemory.")]
    public string Provider { get; set; } = InMemory;

    /// <summary>Opcjonalny plik trwałości trybu InMemory; zmienne środowiskowe są rozwijane.</summary>
    public string? InMemoryFilePath { get; set; }

    public string? ResolvedInMemoryFilePath =>
        string.IsNullOrWhiteSpace(InMemoryFilePath) ? null : Environment.ExpandEnvironmentVariables(InMemoryFilePath);
}

public sealed class CosmosOptions
{
    public const string SectionName = "Cosmos";

    public string? ConnectionString { get; set; }
    public Uri? AccountEndpoint { get; set; }
    public bool AutoCreateDatabase { get; set; }
}

public sealed class AuthOptions : IValidatableObject
{
    public const string SectionName = "Auth";
    public const string LocalDev = "LocalDev";
    public const string EntraId = "EntraId";
    private const int MinSigningKeyLength = 32;

    [Required]
    [RegularExpression("^(LocalDev|EntraId)$", ErrorMessage = "Auth:Mode musi mieć wartość LocalDev albo EntraId.")]
    public string Mode { get; set; } = LocalDev;

    public string? LocalJwtSigningKey { get; set; }
    public string? EntraAuthority { get; set; }
    public string? EntraAudience { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Mode == LocalDev && (LocalJwtSigningKey?.Length ?? 0) < MinSigningKeyLength)
        {
            yield return new ValidationResult(
                $"Auth:LocalJwtSigningKey musi mieć co najmniej {MinSigningKeyLength} znaki w trybie LocalDev.",
                [nameof(LocalJwtSigningKey)]);
        }

        if (Mode == EntraId && (string.IsNullOrWhiteSpace(EntraAuthority) || string.IsNullOrWhiteSpace(EntraAudience)))
        {
            yield return new ValidationResult(
                "Auth:EntraAuthority i Auth:EntraAudience są wymagane w trybie EntraId.",
                [nameof(EntraAuthority), nameof(EntraAudience)]);
        }
    }
}

public sealed class AiEstimatorOptions
{
    public const string SectionName = "AiEstimator";
    public const string HeuristicLocal = "HeuristicLocal";
    public const string OpenAiCompatible = "OpenAiCompatible";

    [Required]
    [RegularExpression("^(HeuristicLocal|OpenAiCompatible)$", ErrorMessage = "AiEstimator:Provider musi mieć wartość HeuristicLocal albo OpenAiCompatible.")]
    public string Provider { get; set; } = HeuristicLocal;

    public Uri? Endpoint { get; set; }
    public string? ApiKey { get; set; }
    public string? Model { get; set; }
}

public sealed class SignalROptions
{
    public const string SectionName = "SignalR";

    public string? ConnectionString { get; set; }
}
