namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>A diagnostic record within a supported envelope.</summary>
public sealed class CliXmlRecord
{
    internal CliXmlRecord(int ordinal,
        CliXmlRecordDisposition disposition,
        CliXmlDiagnosticCode diagnosticCode,
        CliXmlProjectionKind projectionKind,
        CliXmlStreamKind streamKind,
        string? rawStreamName,
        string? displayText)
    {
        Ordinal = ordinal;
        Disposition = disposition;
        DiagnosticCode = diagnosticCode;
        ProjectionKind = projectionKind;
        StreamKind = streamKind;
        RawStreamName = rawStreamName;
        DisplayText = displayText;
    }

    /// <summary>Zero-based position within the frame.</summary>
    public int Ordinal { get; }

    /// <summary>Whether a literal projection was decoded.</summary>
    public CliXmlRecordDisposition Disposition { get; }

    /// <summary>Stable record-level outcome.</summary>
    public CliXmlDiagnosticCode DiagnosticCode { get; }

    /// <summary>Selected literal source.</summary>
    public CliXmlProjectionKind ProjectionKind { get; }

    /// <summary>Classified stream name.</summary>
    public CliXmlStreamKind StreamKind { get; }

    /// <summary>Actual stream attribute, or null if absent.</summary>
    public string? RawStreamName { get; }

    /// <summary>Decoded literal, or null for an unsupported record.</summary>
    public string? DisplayText { get; }
}
