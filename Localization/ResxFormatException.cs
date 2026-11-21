namespace libQBAvalonia.Localization;

// RESXが、XMLとして不正、または言語パックとして扱えない形式であることを表す
public sealed class ResxFormatException : Exception
{
    public ResxFormatException(string message) : base(message)
    {
    }

    public ResxFormatException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
