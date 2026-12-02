namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>Stable outcome independent of input contents and runtime messages.</summary>
public enum CliXmlDiagnosticCode
{
    /// <summary>No diagnostic.</summary>
    None,

    /// <summary>The marker has no complete XML root. An interrupted opening or closing tag consumes the remainder.</summary>
    IncompleteEnvelope,

    /// <summary>The delimited XML is invalid or contains prohibited markup. Decoding resumes after this frame.</summary>
    InvalidXml,

    /// <summary>The root name, namespace, version or direct character content is unsupported.</summary>
    UnsupportedEnvelope,

    /// <summary>The record has no unambiguous supported projection.</summary>
    UnsupportedRecord,

    /// <summary>The input exceeds the code-unit limit.</summary>
    InputLimit,

    /// <summary>An element exceeds the nesting limit.</summary>
    DepthLimit,

    /// <summary>Another marker exceeds the envelope limit.</summary>
    EnvelopeLimit,

    /// <summary>Another root child exceeds the record limit.</summary>
    RecordLimit,
}
