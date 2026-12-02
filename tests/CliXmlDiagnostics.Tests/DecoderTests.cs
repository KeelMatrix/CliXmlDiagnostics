using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using KeelMatrix.CliXmlDiagnostics;

namespace CliXmlDiagnostics.Tests;

public class DecoderTests
{
    internal const string Ns = "http://schemas.microsoft.com/powershell/2004/04";
    internal const string Marker = "#< CLIXML\n";
    internal static string Wrap(string records) => Marker + $"<Objs xmlns='{Ns}' Version='1.1.0.1'>{records}</Objs>";

    internal static CliXmlDocument Decode(string text, CliXmlDecodeOptions? options = null)
    {
        var doc = CliXmlDecoder.Decode(text, options);
        Assert.Same(text, doc.Input);
        int next = 0;
        foreach (var frame in doc.Frames)
        {
            Assert.Equal(next, frame.Start);
            Assert.InRange(frame.Length, 1, text.Length - next);
            next += frame.Length;
            if (frame.Kind != CliXmlFrameKind.Clixml) Assert.Empty(frame.Records);
        }
        Assert.Equal(text.Length, next);
        return doc;
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("#< CLIXML extra\n<Objs/>")]
    [InlineData(" \t#< CLIXML\n<Objs/>")]
    [InlineData("example: #< CLIXML\n<Objs/>")]
    [InlineData("#< clixml")]
    [InlineData("\uFEFF\uFEFF#< CLIXML\n<Objs/>")]
    public void OrdinaryInput(string text)
    {
        var frames = Decode(text).Frames;
        if (text.Length == 0) Assert.Empty(frames);
        else Assert.Equal(CliXmlFrameKind.PlainText, Assert.Single(frames).Kind);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r")]
    [InlineData("\r\n")]
    public void PrefixAdjacentEnvelopesAndNativeTrailer(string newline)
    {
        string first = Wrap("").Replace("\n", newline);
        string second = Wrap("<S>value</S>");
        foreach (string prefix in new[] { "\uFEFF", "🚀" + newline, "text" + newline })
        {
            string trailer = newline + "native status";
            var doc = Decode(prefix + first + second + trailer);
            Assert.Equal(new[] { prefix, first, second, trailer },
                doc.Frames.Select(f => doc.Input.Substring(f.Start, f.Length)));
            Assert.Equal(new[] { CliXmlFrameKind.PlainText, CliXmlFrameKind.Clixml, CliXmlFrameKind.Clixml, CliXmlFrameKind.PlainText },
                doc.Frames.Select(f => f.Kind));
            Assert.Empty(doc.Frames[1].Records);
            Assert.Equal("value", Assert.Single(doc.Frames[2].Records).DisplayText);
        }
    }

    [Fact]
    public void PrefixesCommentsQuotesAndCdataKeepXmlBoundaries()
    {
        string xml = Marker + $"<?xml version='1.0'?>\n<!-- </r> --><p:Objs xmlns:p='{Ns}' Version='1.1.0.1' attr='>'>" +
            "<p:S>a&amp;b<!-- empty --><?test ok?><![CDATA[</p:Objs>\r\n]]>  \r x</p:S></p:Objs>";
        var doc = Decode(xml + "#< CLIXML");
        Assert.Equal("a&b</p:Objs>\r\n  \r x", Assert.Single(doc.Frames[0].Records).DisplayText);
        Assert.Equal(xml.Length, doc.Frames[1].Start);
        Assert.Equal(CliXmlDiagnosticCode.IncompleteEnvelope, doc.Frames[1].DiagnosticCode);
    }

    [Theory]
    [InlineData("</Obj>")]
    [InlineData("<?xml version='1.0'?><!-- lead --></p:Objs>")]
    [InlineData("</Objs></Objs>")]
    public void OrphanCloseConsumesMalformedRemainder(string close)
    {
        string first = Wrap("<S>first</S>");
        string later = Wrap("<S>later</S>");
        foreach (string tail in new[] { "", later, "\nnative", "\nnative\n" + later })
        {
            string remainder = Marker + close + tail;
            var doc = Decode(first + remainder);
            Assert.Equal(2, doc.Frames.Count);
            Assert.Equal("first", Assert.Single(doc.Frames[0].Records).DisplayText);
            var damaged = doc.Frames[1];
            Assert.Equal(CliXmlDiagnosticCode.IncompleteEnvelope, damaged.DiagnosticCode);
            Assert.Equal(remainder, doc.Input.Substring(damaged.Start, damaged.Length));
        }
    }

    [Theory]
    [InlineData("<Objs\n<X/>\nnative")]
    [InlineData("<Objs><S/></Objs")]
    [InlineData("<Objs Version='1.1.0.1'")]
    [InlineData("<Objs/")]
    [InlineData("<Objs><S>early</S><Child/</Objs>")]
    [InlineData("<Objs><S>early</S><Child></Child</Objs>")]
    [InlineData("<Objs a='x<X a='/>")]
    [InlineData("<Objs a=\"x<X a=\"/>")]
    [InlineData("<Objs a='x<y'/>")]
    [InlineData("<Objs<!--x--><X/>")]
    [InlineData("<Objs<![CDATA[x]]><X/>")]
    [InlineData("<Objs<?pi x?><X/>")]
    public void InterruptedTagRetainsRemainder(string fragment)
    {
        string first = Wrap("<S>first</S>");
        string remainder = Marker + fragment + "\n" + Wrap("<S>later</S>");
        var doc = Decode(first + remainder);
        Assert.Equal(2, doc.Frames.Count);
        var previous = doc.Frames[0];
        Assert.Equal((0, first.Length, CliXmlFrameKind.Clixml, CliXmlDiagnosticCode.None),
            (previous.Start, previous.Length, previous.Kind, previous.DiagnosticCode));
        Assert.Equal("first", Assert.Single(previous.Records).DisplayText);
        var damaged = doc.Frames[1];
        Assert.Equal((first.Length, remainder.Length, CliXmlFrameKind.Malformed, CliXmlDiagnosticCode.IncompleteEnvelope),
            (damaged.Start, damaged.Length, damaged.Kind, damaged.DiagnosticCode));
        Assert.Empty(damaged.Records);
    }

    [Theory]
    [InlineData("'")]
    [InlineData("\"")]
    public void DelimitedMultilineTagAllowsFollowingEnvelope(string quote)
    {
        string complete = Marker + $"<Objs xmlns='{Ns}' Version='1.1.0.1'\n a={quote}1>0 &lt; 2{quote}>" +
            "<S>ok</S></Objs \t>";
        string later = Wrap("<S>later</S>");
        var doc = Decode(complete + later);
        Assert.Equal(new[] { complete, later }, doc.Frames.Select(f => doc.Input.Substring(f.Start, f.Length)));
        Assert.Equal(new[] { "ok", "later" }, doc.Frames.Select(f => Assert.Single(f.Records).DisplayText));
    }

    [Fact]
    public void DelimitedMismatchRetainsFollowingRecord()
    {
        string invalid = Wrap("<S></T>");
        string later = Wrap("<S>later</S>");
        var doc = Decode(invalid + later);
        Assert.Equal(2, doc.Frames.Count);
        var failed = doc.Frames[0];
        Assert.Equal((0, invalid.Length, CliXmlFrameKind.Malformed, CliXmlDiagnosticCode.InvalidXml),
            (failed.Start, failed.Length, failed.Kind, failed.DiagnosticCode));
        Assert.Empty(failed.Records);
        var next = doc.Frames[1];
        Assert.Equal((invalid.Length, later.Length, CliXmlFrameKind.Clixml, CliXmlDiagnosticCode.None),
            (next.Start, next.Length, next.Kind, next.DiagnosticCode));
        Assert.Equal("later", Assert.Single(next.Records).DisplayText);
    }

    [Theory]
    [InlineData("message")]
    [InlineData("<![CDATA[ message ]]>")]
    [InlineData("&#x41;")]
    [InlineData("&#xA0;")]
    public void RootCharacterDataPreservesUnsupportedEnvelope(string text)
    {
        foreach (string layout in new[] { text, text + "<S/>", "<S/>" + text, "<S/>" + text + "<S/>" })
        {
            string unsupported = Wrap(layout);
            var doc = Decode(unsupported + Wrap("<S>next</S>"));
            Assert.Equal(2, doc.Frames.Count);
            var frame = doc.Frames[0];
            Assert.Equal(CliXmlDiagnosticCode.UnsupportedEnvelope, frame.DiagnosticCode);
            Assert.Empty(frame.Records);
            Assert.Equal(unsupported, doc.Input.Substring(frame.Start, frame.Length));
            Assert.Equal("next", Assert.Single(doc.Frames[1].Records).DisplayText);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n\t&#x20;<![CDATA[\t]]>")]
    [InlineData("<!-- comment --><?sample data?>")]
    public void FormattingBetweenRecordsIsIgnored(string formatting)
    {
        Assert.Equal(CliXmlFrameKind.Clixml, Assert.Single(Decode(Wrap(formatting)).Frames).Kind);
        var frame = Assert.Single(Decode(Wrap(formatting + "<S>a&#x41;<![CDATA[b]]></S>" + formatting)).Frames);
        Assert.Equal("aAb", Assert.Single(frame.Records).DisplayText);
    }

    [Theory]
    [InlineData("#< CLIXML")]
    [InlineData("#< CLIXML\n<Objs><S>unfinished")]
    [InlineData("#< CLIXML\n<!-- unfinished")]
    [InlineData("#< CLIXML\n<Objs prop='unterminated>")]
    public void IncompleteRemainderIsOneFrame(string input)
    {
        var frame = Assert.Single(Decode(input + "\n" + Wrap("<S/>")).Frames);
        Assert.Equal(CliXmlFrameKind.Malformed, frame.Kind);
    }

    [Theory]
    [InlineData("<Objs Version='1.1.0.1'/>", CliXmlDiagnosticCode.UnsupportedEnvelope)]
    [InlineData("<Objs xmlns='NS' Version='2.0'/>", CliXmlDiagnosticCode.UnsupportedEnvelope)]
    [InlineData("<Root xmlns='NS' Version='1.1.0.1'/>", CliXmlDiagnosticCode.UnsupportedEnvelope)]
    [InlineData("<Objs xmlns='NS' Version='1.1.0.1'><S></T></Objs>", CliXmlDiagnosticCode.InvalidXml)]
    [InlineData("<!DOCTYPE Objs><Objs/>", CliXmlDiagnosticCode.InvalidXml)]
    [InlineData("<!DOCTYPE Objs [<!ENTITY sample 'demo'>]><Objs>&sample;</Objs>", CliXmlDiagnosticCode.InvalidXml)]
    [InlineData("<Objs>&unknown;</Objs>", CliXmlDiagnosticCode.InvalidXml)]
    [InlineData("<Objs>&#0;</Objs>", CliXmlDiagnosticCode.InvalidXml)]
    public void DelimitedFailuresPermitFollowingFrames(string xml, CliXmlDiagnosticCode diagnostic)
    {
        var doc = Decode(Marker + xml.Replace("NS", Ns) + Wrap(""));
        Assert.Equal(diagnostic, doc.Frames[0].DiagnosticCode);
        Assert.Equal(CliXmlFrameKind.Clixml, doc.Frames[1].Kind);
    }

    [Theory]
    [InlineData(null, CliXmlStreamKind.Output)]
    [InlineData("oUtPuT", CliXmlStreamKind.Output)]
    [InlineData("ERROR", CliXmlStreamKind.Error)]
    [InlineData("warning", CliXmlStreamKind.Warning)]
    [InlineData("Verbose", CliXmlStreamKind.Verbose)]
    [InlineData("debug", CliXmlStreamKind.Debug)]
    [InlineData("Information", CliXmlStreamKind.Information)]
    [InlineData("Progress", CliXmlStreamKind.Progress)]
    [InlineData("future", CliXmlStreamKind.Unknown)]
    [InlineData("1", CliXmlStreamKind.Unknown)]
    [InlineData(" Error ", CliXmlStreamKind.Unknown)]
    [InlineData("", CliXmlStreamKind.Unknown)]
    public void LabelsArePreserved(string? label, CliXmlStreamKind stream)
    {
        string attribute = label == null ? "" : $" S='{label}'";
        var record = Assert.Single(Decode(Wrap($"<S{attribute}>value</S>")).Frames[0].Records);
        Assert.Equal(label, record.RawStreamName);
        Assert.Equal(stream, record.StreamKind);
        Assert.Equal(stream == CliXmlStreamKind.Unknown ? null : "value", record.DisplayText);
    }

    [Theory]
    [InlineData("<S/>", CliXmlProjectionKind.String, "")]
    [InlineData("<S>_x005F_x0041_ _xD83d__xDE00_ _x0000_</S>", CliXmlProjectionKind.String, "_x0041_ 😀 \0")]
    [InlineData("<S>_X0041_ _x0G00_ _xABC_</S>", CliXmlProjectionKind.String, "_X0041_ _x0G00_ _xABC_")]
    [InlineData("<Obj><TN><T>Type</T></TN><ToString>message</ToString></Obj>", CliXmlProjectionKind.ObjectToString, "message")]
    [InlineData("<Obj S='Progress'><MS><PR><AV>working</AV></PR></MS></Obj>", CliXmlProjectionKind.ProgressActivity, "working")]
    [InlineData("<Obj S='Information'><MS><S N='MessageData'>event</S></MS></Obj>", CliXmlProjectionKind.InformationMessage, "event")]
    [InlineData("<Obj S='Progress'><MS><PR><AV>a</AV><AV>b</AV></PR></MS><ToString/></Obj>", CliXmlProjectionKind.ObjectToString, "")]
    public void ProjectsOnlySelectedLiteral(string child, CliXmlProjectionKind kind, string expected)
    {
        var frame = Assert.Single(Decode(Wrap("<S/>" + child)).Frames);
        var actual = frame.Records[1];
        Assert.Equal(1, actual.Ordinal);
        Assert.Equal(CliXmlRecordDisposition.Decoded, actual.Disposition);
        Assert.Equal(CliXmlDiagnosticCode.None, actual.DiagnosticCode);
        Assert.Equal(kind, actual.ProjectionKind);
        Assert.Equal(expected, actual.DisplayText);
    }

    [Theory]
    [InlineData("<S xmlns='urn:other'>foreign</S>")]
    [InlineData("<Ref RefId='1'/>")]
    [InlineData("<S>one<Obj/>two</S>")]
    [InlineData("<S>_xDC00_</S>")]
    [InlineData("<S>_xD800_</S>")]
    [InlineData("<S>_xD800__xD801_</S>")]
    [InlineData("<S>_xD800_.x</S>")]
    [InlineData("<Obj><ToString>a</ToString><ToString>b</ToString></Obj>")]
    [InlineData("<Obj S='Information'><ToString><S/></ToString><MS><S N='MessageData'/></MS></Obj>")]
    [InlineData("<Obj S='Information'><MS><S N='MessageData'/></MS><MS><S N='MessageData'/></MS></Obj>")]
    [InlineData("<Obj S='Progress'><MS><PR><AV>a</AV></PR><PR><AV>b</AV></PR></MS></Obj>")]
    [InlineData("<Obj S='Progress'><MS><PR><AV xmlns='x'>a</AV></PR></MS></Obj>")]
    [InlineData("<Obj S='Progress'><MS xmlns='x'><PR><AV>a</AV></PR></MS></Obj>")]
    [InlineData("<Obj S='Progress'><MS><PR><AV><S/></AV></PR></MS></Obj>")]
    [InlineData("<Obj S='Progress'><MS><Other><PR><AV>a</AV></PR></Other></MS></Obj>")]
    [InlineData("<Obj S='Error'><MS><S N='MessageData'>other channel</S></MS></Obj>")]
    [InlineData("<Obj><MS><S N='Unexpected'>raw</S></MS></Obj>")]
    public void UnsupportedRecordsRetainTheirContainingFrame(string child)
    {
        var frame = Assert.Single(Decode(Wrap(child + "<S>known</S>")).Frames);
        Assert.Equal(CliXmlDiagnosticCode.None, frame.DiagnosticCode);
        Assert.Equal(2, frame.Records.Count);
        var record = frame.Records[0];
        Assert.Equal(CliXmlRecordDisposition.Unsupported, record.Disposition);
        Assert.Equal(CliXmlDiagnosticCode.UnsupportedRecord, record.DiagnosticCode);
        Assert.Equal(CliXmlProjectionKind.None, record.ProjectionKind);
        Assert.Null(record.DisplayText);
        Assert.Equal("known", frame.Records[1].DisplayText);
    }

    [Fact]
    public void ConcurrentCallsKeepTheirOwnImmutableResults()
    {
        Parallel.For(0, 128, i =>
        {
            var doc = Decode(Wrap($"<S>{i}</S>"));
            Assert.Equal(i.ToString(), doc.Frames[0].Records[0].DisplayText);
            Assert.Throws<NotSupportedException>(() => ((IList<CliXmlFrame>)doc.Frames).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<CliXmlRecord>)doc.Frames[0].Records).Clear());
        });
    }
}
