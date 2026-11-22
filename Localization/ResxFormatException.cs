namespace libQBAvalonia.Localization;

public sealed class ResxFormatException : Exception
{
    public ResxFormatException(string message) : base(message)
    {
    }

    public ResxFormatException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
