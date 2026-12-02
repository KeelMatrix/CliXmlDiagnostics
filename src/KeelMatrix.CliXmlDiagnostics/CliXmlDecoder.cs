using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Xml;

namespace KeelMatrix.CliXmlDiagnostics;

/// <summary>Decodes literal diagnostics from already captured PowerShell output.</summary>
public static class CliXmlDecoder
{
    internal const string ProtocolNamespace = "http://schemas.microsoft.com/powershell/2004/04";

    /// <summary>Partitions the original input into ordered ranges and projects supported records.</summary>
    /// <param name="input">Captured text. The document retains this string.</param>
    /// <param name="options">Optional immutable budgets. Null uses the hard ceilings.</param>
    /// <param name="cancellationToken">Cancellation discards the entire operation.</param>
    /// <returns>A complete partition. An interrupted tag leaves one record-free frame from its marker to the end of the input.</returns>
    /// <exception cref="ArgumentNullException">The capture is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    public static CliXmlDocument Decode(string input, CliXmlDecodeOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (input is null) throw new ArgumentNullException(nameof(input));
        cancellationToken.ThrowIfCancellationRequested();
        options ??= new CliXmlDecodeOptions();
        var frames = new List<CliXmlFrame>();
        if (input.Length > options.MaxInputCodeUnits)
        {
            frames.Add(Frame(0, input.Length, CliXmlDiagnosticCode.InputLimit));
        }
        else
        {
            var scanner = new EnvelopeScanner(input, cancellationToken);
            int envelopes = 0;
            int recordsLeft = options.MaxRecords;
            while (scanner.Position < input.Length)
            {
                int start = scanner.Position;
                int marker = scanner.FindMarker();
                if (marker > start)
                    frames.Add(new CliXmlFrame(start, marker - start, CliXmlFrameKind.PlainText,
                        CliXmlDiagnosticCode.None, Array.Empty<CliXmlRecord>()));
                if (marker == input.Length) break;
                if (++envelopes > options.MaxEnvelopes)
                {
                    frames.Add(Frame(marker, input.Length - marker, CliXmlDiagnosticCode.EnvelopeLimit));
                    break;
                }

                int xmlStart = scanner.Position;
                var outcome = scanner.FindRootEnd(options.MaxXmlDepth);
                if (outcome != CliXmlDiagnosticCode.None)
                {
                    frames.Add(Frame(marker, input.Length - marker, outcome));
                    break;
                }

                var frame = ReadEnvelope(input, marker, xmlStart, scanner.Position, ref recordsLeft, cancellationToken);
                frames.Add(frame);
                if (frame.Kind == CliXmlFrameKind.LimitExceeded) break;
            }
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new CliXmlDocument(input, frames.AsReadOnly());
    }

    private static CliXmlFrame ReadEnvelope(string input, int start, int xmlStart, int end,
        ref int recordsLeft, CancellationToken cancellation)
    {
        string xml = input.Substring(xmlStart, end - xmlStart);
        try
        {
            // Validate XML 1.0 (including character references) before the non-normalizing
            // projection pass. Each pass sees only this envelope and discards its reader.
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            bool supported = false;
            using (var reader = XmlReader.Create(new StringReader(xml), settings))
            {
                while (reader.Read())
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (reader.NodeType == XmlNodeType.Element)
                    {
                        if (reader.Depth == 0)
                            supported = IsElement(reader, "Objs") && reader.GetAttribute("Version", "") == "1.1.0.1";
                        else if (reader.Depth == 1 && --recordsLeft < 0)
                            return Frame(start, input.Length - start, CliXmlDiagnosticCode.RecordLimit);
                    }
                    else if (supported && reader.Depth == 1 && reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA)
                    {
                        foreach (char value in reader.Value)
                        {
                            if (value is ' ' or '\t' or '\r' or '\n') continue;
                            supported = false;
                            break;
                        }
                    }
                }
            }
            if (!supported) return Frame(start, end - start, CliXmlDiagnosticCode.UnsupportedEnvelope);

            using var literalReader = new XmlTextReader(new StringReader(xml))
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                Normalization = false
            };
            var records = new List<CliXmlRecord>();
            while (literalReader.Read())
            {
                cancellation.ThrowIfCancellationRequested();
                if (literalReader.NodeType == XmlNodeType.Element && literalReader.Depth == 1)
                    records.Add(RecordProjection.Read(literalReader, records.Count, cancellation));
            }
            return new CliXmlFrame(start, end - start, CliXmlFrameKind.Clixml, CliXmlDiagnosticCode.None, records.AsReadOnly());
        }
        catch (XmlException)
        {
            return Frame(start, end - start, CliXmlDiagnosticCode.InvalidXml);
        }
    }

    internal static bool IsElement(XmlReader reader, string name) =>
        reader.LocalName == name && reader.NamespaceURI == ProtocolNamespace;

    private static CliXmlFrame Frame(int start, int length, CliXmlDiagnosticCode code)
    {
        var kind = code switch
        {
            CliXmlDiagnosticCode.IncompleteEnvelope or CliXmlDiagnosticCode.InvalidXml => CliXmlFrameKind.Malformed,
            CliXmlDiagnosticCode.UnsupportedEnvelope => CliXmlFrameKind.Unsupported,
            _ => CliXmlFrameKind.LimitExceeded
        };
        return new CliXmlFrame(start, length, kind, code, Array.Empty<CliXmlRecord>());
    }
}
