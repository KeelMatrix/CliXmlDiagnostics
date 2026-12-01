namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>Whether a display literal was recovered.</summary>
public enum CliXmlRecordDisposition
{
    /// <summary>A literal display value is available.</summary>
    Decoded,

    /// <summary>Inspect the containing frame for the original data.</summary>
    Unsupported,
}
