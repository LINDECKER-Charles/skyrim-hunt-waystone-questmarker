namespace WayStonesQuestMarkers;

/// <summary>Expected failure with a user-facing message (no stack trace is printed).</summary>
internal sealed class ModException : Exception
{
    public ModException()
    {
    }

    public ModException(string message)
        : base(message)
    {
    }

    public ModException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Message followed by one bulleted line per detail.</summary>
    public static ModException WithDetails(string message, IEnumerable<string> details) =>
        new(message + string.Concat(details.Select(d => $"{Environment.NewLine}   - {d}")));
}
