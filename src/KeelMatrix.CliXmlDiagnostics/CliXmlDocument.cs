using System.Collections.Generic;

namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>The original capture and its complete, ordered partition into frames.</summary>
public sealed class CliXmlDocument
{
    internal CliXmlDocument(string input,
        IReadOnlyList<CliXmlFrame> frames)
    {
        Input = input;
        Frames = frames;
    }

    /// <summary>The same immutable string passed to Decode.</summary>
    public string Input { get; }

    /// <summary>Adjacent, non-overlapping ranges in input order.</summary>
    public IReadOnlyList<CliXmlFrame> Frames { get; }
}
