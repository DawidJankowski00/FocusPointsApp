namespace FocusPoints.Api.Data;

/// <summary>Konflikt optymistycznej współbieżności (ETag profilu).</summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("Konflikt zapisu danych użytkownika.")
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Baza danych jest nieosiągalna (HTTP 503, nigdy crash procesu).</summary>
public sealed class StorageUnavailableException : Exception
{
    public StorageUnavailableException()
        : base("Magazyn danych jest niedostępny.")
    {
    }

    public StorageUnavailableException(string message)
        : base(message)
    {
    }

    public StorageUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
