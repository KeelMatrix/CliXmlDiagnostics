using System;
using System.Text;
using System.Threading;
using System.Xml;
using static KeelMatrix.CliXmlDiagnostics.CliXmlDecoder;

namespace KeelMatrix.CliXmlDiagnostics;

internal static class RecordProjection
{
    internal static CliXmlRecord Read(XmlReader reader, int ordinal, CancellationToken cancellation)
    {
        string? label = reader.GetAttribute("S", "");
        var stream = Classify(label);
        var kind = CliXmlProjectionKind.None;
        string? text = null;
        if (stream != CliXmlStreamKind.Unknown)
        {
            if (IsElement(reader, "S"))
            {
                kind = CliXmlProjectionKind.String;
                text = ReadLiteral(reader, cancellation);
            }
            else if (IsElement(reader, "Obj") && !reader.IsEmptyElement)
            {
                (kind, text) = ReadObject(reader, stream, cancellation);
            }
        }

        if (text != null) text = LiteralEscapes.Decode(text, cancellation);
        return text == null
            ? new CliXmlRecord(ordinal, CliXmlRecordDisposition.Unsupported, CliXmlDiagnosticCode.UnsupportedRecord,
                CliXmlProjectionKind.None, stream, label, null)
            : new CliXmlRecord(ordinal, CliXmlRecordDisposition.Decoded, CliXmlDiagnosticCode.None,
                kind, stream, label, text);
    }

    private static (CliXmlProjectionKind, string?) ReadObject(XmlReader reader, CliXmlStreamKind stream,
        CancellationToken cancellation)
    {
        bool inMembers = false, inProgress = false;
        int directCount = 0, memberCount = 0;
        string? directText = null, memberText = null;
        while (reader.Read() && reader.Depth > 1)
        {
            cancellation.ThrowIfCancellationRequested();
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.Depth == 2)
            {
                inMembers = IsElement(reader, "MS");
                inProgress = false;
                if (IsElement(reader, "ToString"))
                {
                    directCount++;
                    directText = ReadLiteral(reader, cancellation);
                }
            }
            else if (inMembers && reader.Depth == 3)
            {
                inProgress = IsElement(reader, "PR");
                if (stream == CliXmlStreamKind.Information && IsElement(reader, "S") &&
                    reader.GetAttribute("N", "") == "MessageData")
                {
                    memberCount++;
                    memberText = ReadLiteral(reader, cancellation);
                }
            }
            else if (stream == CliXmlStreamKind.Progress && inProgress && reader.Depth == 4 && IsElement(reader, "AV"))
            {
                memberCount++;
                memberText = ReadLiteral(reader, cancellation);
            }
        }

        if (directCount > 0)
            return (CliXmlProjectionKind.ObjectToString, directCount == 1 ? directText : null);

        var kind = stream == CliXmlStreamKind.Progress ? CliXmlProjectionKind.ProgressActivity : CliXmlProjectionKind.InformationMessage;
        return (kind, memberCount == 1 ? memberText : null);
    }

    private static string? ReadLiteral(XmlReader reader, CancellationToken cancellation)
    {
        if (reader.IsEmptyElement) return string.Empty;
        int depth = reader.Depth;
        bool nested = false;
        string? first = null;
        StringBuilder? segments = null;
        while (reader.Read() && reader.Depth > depth)
        {
            cancellation.ThrowIfCancellationRequested();
            if (reader.NodeType == XmlNodeType.Element) nested = true;
            if (nested || reader.NodeType is not (XmlNodeType.Text or XmlNodeType.CDATA or
                XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace)) continue;
            if (first == null) first = reader.Value;
            else (segments ??= new StringBuilder(first)).Append(reader.Value);
        }
        return nested ? null : segments?.ToString() ?? first ?? string.Empty;
    }

    private static CliXmlStreamKind Classify(string? label)
    {
        if (label == null || Match("Output")) return CliXmlStreamKind.Output;
        if (Match("Error")) return CliXmlStreamKind.Error;
        if (Match("Warning")) return CliXmlStreamKind.Warning;
        if (Match("Verbose")) return CliXmlStreamKind.Verbose;
        if (Match("Debug")) return CliXmlStreamKind.Debug;
        if (Match("Information")) return CliXmlStreamKind.Information;
        if (Match("Progress")) return CliXmlStreamKind.Progress;
        return CliXmlStreamKind.Unknown;

        bool Match(string expected) => string.Equals(label, expected, StringComparison.OrdinalIgnoreCase);
    }
}
