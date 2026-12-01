namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>The source of a decoded literal.</summary>
public enum CliXmlProjectionKind
{
    /// <summary>No display projection.</summary>
    None,

    /// <summary>A literal string record.</summary>
    String,

    /// <summary>A literal ToString member.</summary>
    ObjectToString,

    /// <summary>A literal progress activity.</summary>
    ProgressActivity,

    /// <summary>A literal information message.</summary>
    InformationMessage,
}
