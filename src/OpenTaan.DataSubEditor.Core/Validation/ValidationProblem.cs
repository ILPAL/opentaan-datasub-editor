using OpenTaan.DataSubEditor.Core.Model;

namespace OpenTaan.DataSubEditor.Core.Validation;

public enum ProblemSeverity
{
    /// <summary>Suspicious, but the file can be saved.</summary>
    Warning,

    /// <summary>The file cannot be saved like this.</summary>
    Error,
}

/// <summary>Something wrong with a record, or with one of its fields.</summary>
public sealed record ValidationProblem(ProblemSeverity Severity, string Message, RecordNode Node, RecordField? Field = null)
{
    public bool IsError => Severity == ProblemSeverity.Error;

    public string Location => NodeLabels.Path(Node);
}
