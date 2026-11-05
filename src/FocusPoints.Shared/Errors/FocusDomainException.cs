namespace FocusPoints.Shared.Errors;

/// <summary>Błąd reguły biznesowej z kodem z <see cref="ErrorCodes"/> i komunikatem po polsku.</summary>
public sealed class FocusDomainException : Exception
{
    public FocusDomainException()
        : this(ErrorCodes.InternalError, string.Empty)
    {
    }

    public FocusDomainException(string message)
        : this(ErrorCodes.ValidationFailed, message)
    {
    }

    public FocusDomainException(string message, Exception innerException)
        : base(message, innerException)
    {
        ErrorCode = ErrorCodes.InternalError;
    }

    public FocusDomainException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public string ErrorCode { get; }
}
