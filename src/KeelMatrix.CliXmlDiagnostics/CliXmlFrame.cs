using System.Collections.Generic;

namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>A range within the original captured string.</summary>
public sealed class CliXmlFrame
{
    internal CliXmlFrame(int start,
        int length,
        CliXmlFrameKind kind,
        CliXmlDiagnosticCode diagnosticCode,
        IReadOnlyList<CliXmlRecord> records)
    {
        Start = start;
        Length = length;
        Kind = kind;
        DiagnosticCode = diagnosticCode;
        Records = records;
    }

    /// <summary>Zero-based UTF-16 offset.</summary>
    public int Start { get; }

    /// <summary>Length in UTF-16 code units.</summary>
    public int Length { get; }

    /// <summary>Classification of this input range.</summary>
    public CliXmlFrameKind Kind { get; }

    /// <summary>Stable frame-level outcome.</summary>
    public CliXmlDiagnosticCode DiagnosticCode { get; }

    /// <summary>Projected or unsupported children in original order.</summary>
    public IReadOnlyList<CliXmlRecord> Records { get; }
}
