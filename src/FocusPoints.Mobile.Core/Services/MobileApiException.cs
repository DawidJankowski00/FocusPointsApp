namespace FocusPoints.Mobile.Core.Services;

/// <summary>Błąd API lub sieci z komunikatem po polsku, gotowym do pokazania użytkownikowi.</summary>
public sealed class MobileApiException : Exception
{
    public const string NetworkError = "NETWORK_ERROR";

    public MobileApiException()
        : this(NetworkError, string.Empty)
    {
    }

    public MobileApiException(string message)
        : this(NetworkError, message)
    {
    }

    public MobileApiException(string message, Exception innerException)
        : base(message, innerException)
    {
        ErrorCode = NetworkError;
    }

    public MobileApiException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }

    public string ErrorCode { get; }

    public bool IsNetworkError => ErrorCode == NetworkError;
}
