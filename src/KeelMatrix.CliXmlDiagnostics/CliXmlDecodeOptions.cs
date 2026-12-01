using System;

namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>Immutable limits for a single decode operation. Depth counts the root as one.</summary>
public sealed class CliXmlDecodeOptions
{
    internal const int InputCeiling = 4_194_304;
    internal const int DepthCeiling = 64;
    internal const int EnvelopeCeiling = 4_096;
    internal const int RecordCeiling = 32_768;

    /// <summary>Creates limits in UTF-16 code units, open element levels, marked envelopes and root-child elements.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A limit is zero, negative or above its default.</exception>
    public CliXmlDecodeOptions(int maxInputCodeUnits = InputCeiling, int maxXmlDepth = DepthCeiling,
        int maxEnvelopes = EnvelopeCeiling, int maxRecords = RecordCeiling)
    {
        MaxInputCodeUnits = Check(maxInputCodeUnits, InputCeiling, nameof(maxInputCodeUnits));
        MaxXmlDepth = Check(maxXmlDepth, DepthCeiling, nameof(maxXmlDepth));
        MaxEnvelopes = Check(maxEnvelopes, EnvelopeCeiling, nameof(maxEnvelopes));
        MaxRecords = Check(maxRecords, RecordCeiling, nameof(maxRecords));
    }

    /// <summary>Maximum length of the captured string.</summary>
    public int MaxInputCodeUnits { get; }

    /// <summary>Maximum element depth including the root.</summary>
    public int MaxXmlDepth { get; }

    /// <summary>Maximum number of marked envelopes in the capture.</summary>
    public int MaxEnvelopes { get; }

    /// <summary>Maximum number of root-child elements across envelopes.</summary>
    public int MaxRecords { get; }

    private static int Check(int value, int ceiling, string name) =>
        value >= 1 && value <= ceiling ? value : throw new ArgumentOutOfRangeException(name);
}
