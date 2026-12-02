using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using KeelMatrix.CliXmlDiagnostics;
using static CliXmlDiagnostics.Tests.DecoderTests;

namespace CliXmlDiagnostics.Tests;

public class BudgetTests(ITestOutputHelper output)
{
    [Fact]
    public void OptionsRejectEachOutOfRangeValue()
    {
        var defaults = new CliXmlDecodeOptions();
        Assert.Equal((4194304, 64, 4096, 32768), (defaults.MaxInputCodeUnits, defaults.MaxXmlDepth,
            defaults.MaxEnvelopes, defaults.MaxRecords));
        foreach (int bad in new[] { int.MinValue, -1, 0, int.MaxValue })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxInputCodeUnits: bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxXmlDepth: bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxEnvelopes: bad));
            Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxRecords: bad));
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxInputCodeUnits: 4194305));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxXmlDepth: 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxEnvelopes: 4097));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CliXmlDecodeOptions(maxRecords: 32769));
        Assert.Throws<ArgumentNullException>(() => CliXmlDecoder.Decode(null!));
    }

    [Fact]
    public void PreCanceledTokenWinsEvenForEmptyAndOversizedInput()
    {
        foreach (string input in new[] { "", "ab", Wrap("<S/>") })
        {
            var token = new CancellationToken(true);
            var error = Assert.Throws<OperationCanceledException>(() =>
                CliXmlDecoder.Decode(input, new CliXmlDecodeOptions(maxInputCodeUnits: 1), token));
            Assert.Equal(token, error.CancellationToken);
        }
    }

    [Fact]
    public void CodeUnitsIncludeSurrogatePairs()
    {
        var limit = new CliXmlDecodeOptions(maxInputCodeUnits: 2);
        Assert.Equal(CliXmlFrameKind.PlainText, Assert.Single(Decode("😀", limit).Frames).Kind);
        Assert.Equal(CliXmlDiagnosticCode.InputLimit, Assert.Single(Decode("😀x", limit).Frames).DiagnosticCode);
    }

    [Fact]
    public void AllHardCeilingsAcceptTheBoundaryAndRejectTheNextUnit()
    {
        string max = new string('x', 4194304);
        Assert.Equal(CliXmlFrameKind.PlainText, Assert.Single(Decode(max).Frames).Kind);
        Assert.Equal(CliXmlDiagnosticCode.InputLimit, Assert.Single(Decode(max + "x").Frames).DiagnosticCode);

        string depth = string.Concat(Enumerable.Repeat("<d>", 62));
        string ends = string.Concat(Enumerable.Repeat("</d>", 62));
        Assert.Equal(CliXmlFrameKind.Clixml, Assert.Single(Decode(Wrap(depth + "<S/>" + ends)).Frames).Kind);
        Assert.Equal(CliXmlDiagnosticCode.DepthLimit, Assert.Single(Decode(Wrap(depth + "<d><S/></d>" + ends)).Frames).DiagnosticCode);

        string envelopes = string.Concat(Enumerable.Repeat(Wrap(""), 4096));
        Assert.Equal(4096, Decode(envelopes).Frames.Count);
        var more = Decode(envelopes + Wrap(""));
        Assert.Equal(4097, more.Frames.Count);
        Assert.Equal(CliXmlDiagnosticCode.EnvelopeLimit, more.Frames[^1].DiagnosticCode);

        string records = string.Concat(Enumerable.Repeat("<S/>", 32768));
        Assert.Equal(32768, Assert.Single(Decode(Wrap(records)).Frames).Records.Count);
        Assert.Equal(CliXmlDiagnosticCode.RecordLimit, Assert.Single(Decode(Wrap(records + "<R/>")).Frames).DiagnosticCode);
    }

    [Fact]
    public void LaterFailuresRetainEarlierFramesAndTheWholeRemainder()
    {
        string prefix = Wrap("<S>first</S>") + "\nplain\n";
        string failing = Wrap("<S/><Obj><ToString>second</ToString></Obj>") + "\ntrailer\n" + Wrap("");
        foreach (var (options, code) in new[]
        {
            (new CliXmlDecodeOptions(maxEnvelopes: 1), CliXmlDiagnosticCode.EnvelopeLimit),
            (new CliXmlDecodeOptions(maxRecords: 2), CliXmlDiagnosticCode.RecordLimit),
            (new CliXmlDecodeOptions(maxXmlDepth: 2), CliXmlDiagnosticCode.DepthLimit)
        })
        {
            var doc = Decode(prefix + failing, options);
            Assert.Equal("first", doc.Frames[0].Records[0].DisplayText);
            Assert.Equal(3, doc.Frames.Count);
            Assert.Equal(code, doc.Frames[2].DiagnosticCode);
            Assert.Equal((prefix.Length, failing.Length), (doc.Frames[2].Start, doc.Frames[2].Length));
        }
    }

    [Theory]
    [InlineData("<S", CliXmlFrameKind.Malformed, CliXmlDiagnosticCode.IncompleteEnvelope)]
    [InlineData("<S/></Objs>", CliXmlFrameKind.LimitExceeded, CliXmlDiagnosticCode.DepthLimit)]
    public void DepthBudgetCountsOnlyDelimitedChildren(string child, CliXmlFrameKind kind, CliXmlDiagnosticCode code)
    {
        string first = Wrap("");
        string remainder = Marker + "<Objs>" + child;
        var doc = Decode(first + remainder, new CliXmlDecodeOptions(maxXmlDepth: 1));
        Assert.Equal(2, doc.Frames.Count);
        var previous = doc.Frames[0];
        Assert.Equal((0, first.Length, CliXmlFrameKind.Clixml, CliXmlDiagnosticCode.None),
            (previous.Start, previous.Length, previous.Kind, previous.DiagnosticCode));
        Assert.Empty(previous.Records);
        var frame = doc.Frames[1];
        Assert.Equal((first.Length, remainder.Length, kind, code), (frame.Start, frame.Length, frame.Kind, frame.DiagnosticCode));
        Assert.Empty(frame.Records);
    }

    [Fact]
    public void GeneratedCapturesAlwaysReconstruct()
    {
        var random = new Random(3171);
        string[] tokens = [Marker, "\r", "\uFEFF", "#", "<Objs>", "</Objs>", "<S/>", "<", ">",
            "<!--", "-->", "<?", "?>", "<![CDATA[", "]]>", "'/>", Wrap(""), Wrap("<S>x</S>"), "😀", "\uD800"];
        for (int i = 0; i < 1000; i++)
        {
            string input = string.Concat(Enumerable.Range(0, random.Next(40)).Select(_ => tokens[random.Next(tokens.Length)]));
            Decode(input, new CliXmlDecodeOptions(maxXmlDepth: 6, maxEnvelopes: 3, maxRecords: 3));
        }
    }

    [Fact]
    public void MaximumCaptureRetainsOneLargeLiteral()
    {
        string empty = Wrap("<S></S>");
        string literal = new string('a', 4194304 - empty.Length);
        string input = Wrap("<S>" + literal + "</S>");
        Assert.Equal(4194304, input.Length);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var doc = CliXmlDecoder.Decode(input);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Same(input, doc.Input);
        Assert.Equal(input.Length, Assert.Single(doc.Frames).Length);
        Assert.Equal(literal, Assert.Single(doc.Frames[0].Records).DisplayText);
        Assert.InRange(allocated, 1, 160L * 1024 * 1024);
        output.WriteLine($"Maximum input allocated {allocated} bytes.");
    }

    [Fact]
    public void LargeCaptureHasBoundedAllocation()
    {
        const int count = 25000;
        string input = Wrap(string.Concat(Enumerable.Repeat("<S S='Error'>diagnostic_x000D__x000A_</S>", count)));
        Decode(Wrap("<S>warmup</S>"));
        long before = GC.GetAllocatedBytesForCurrentThread();
        var timer = Stopwatch.StartNew();
        var doc = CliXmlDecoder.Decode(input);
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"{input.Length} UTF-16 units, {count} records, {bytes} allocated bytes, {timer.ElapsedMilliseconds} ms");
        Assert.Equal(count, doc.Frames[0].Records.Count);
        Assert.Same(input, doc.Input);
        Assert.InRange(bytes, 1, 128L * 1024 * 1024);
    }
}
