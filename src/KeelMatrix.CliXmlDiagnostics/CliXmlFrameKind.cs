namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>Classification of an original input range.</summary>
public enum CliXmlFrameKind
{
    /// <summary>Ordinary captured text.</summary>
    PlainText,

    /// <summary>A supported diagnostic envelope.</summary>
    Clixml,

    /// <summary>An invalid or incomplete XML envelope.</summary>
    Malformed,

    /// <summary>A well-formed envelope with an unrecognized root or version.</summary>
    Unsupported,

    /// <summary>The unprocessed remainder after a budget was exceeded.</summary>
    LimitExceeded,
}
