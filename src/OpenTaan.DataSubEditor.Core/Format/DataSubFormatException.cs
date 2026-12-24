namespace OpenTaan.DataSubEditor.Core.Format;

/// <summary>A file that is not a DataSub table, or is damaged. The message is meant for the user.</summary>
public sealed class DataSubFormatException : Exception
{
    public DataSubFormatException(string message)
        : base(message)
    {
    }

    public DataSubFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
