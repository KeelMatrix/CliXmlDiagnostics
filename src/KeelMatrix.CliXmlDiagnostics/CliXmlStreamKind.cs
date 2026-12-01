namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>PowerShell stream associated with a record.</summary>
public enum CliXmlStreamKind
{
    /// <summary>The Output stream.</summary>
    Output,

    /// <summary>The Error stream.</summary>
    Error,

    /// <summary>The Warning stream.</summary>
    Warning,

    /// <summary>The Verbose stream.</summary>
    Verbose,

    /// <summary>The Debug stream.</summary>
    Debug,

    /// <summary>The Information stream.</summary>
    Information,

    /// <summary>The Progress stream.</summary>
    Progress,

    /// <summary>An unrecognized stream label.</summary>
    Unknown,
}
