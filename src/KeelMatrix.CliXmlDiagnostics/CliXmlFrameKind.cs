namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>Classification of an original input range.</summary>
public enum CliXmlFrameKind
{
    /// <summary>Ordinary captured text.</summary>
    PlainText,

    /// <summary>A supported diagnostic envelope.</summary>
    Clixml,

    /// <summary>A delimited invalid envelope or the remaining input from an incomplete envelope. Its record list is empty.</summary>
    Malformed,

    /// <summary>A well-formed envelope with an unrecognized root, version or direct character content.</summary>
    Unsupported,

    /// <summary>The unprocessed remainder after a budget was exceeded.</summary>
    LimitExceeded,
}
