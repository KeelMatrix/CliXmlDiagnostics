using System;
using KeelMatrix.CliXmlDiagnostics;

const string captured = "#< CLIXML\n" +
    "<Objs xmlns=\"http://schemas.microsoft.com/powershell/2004/04\" Version=\"1.1.0.1\">" +
    "<S S=\"Error\">Operation failed_x000D__x000A_</S></Objs>\nNative trailer";

var document = CliXmlDecoder.Decode(captured);
var error = document.Frames[0].Records[0];
var trailer = document.Frames[1];
Console.Write(error.DisplayText); // The example uses trusted synthetic text.
Console.WriteLine(document.Input.Substring(trailer.Start, trailer.Length));

CheckRanges(captured, document);
if (document.Frames.Count != 2 || document.Frames[0].Records.Count != 1 ||
    error.DisplayText != "Operation failed\r\n" || error.StreamKind != CliXmlStreamKind.Error ||
    trailer.Kind != CliXmlFrameKind.PlainText || document.Input.Substring(trailer.Start) != "\nNative trailer")
    throw new InvalidOperationException("Unexpected quick-start output.");

CheckSingle("#< CLIXML\n<Objs>", CliXmlFrameKind.Malformed, CliXmlDiagnosticCode.IncompleteEnvelope);
CheckSingle("#< CLIXML\n</Obj>" + captured, CliXmlFrameKind.Malformed, CliXmlDiagnosticCode.IncompleteEnvelope);
CheckSingle(Wrap("<S>&undefined;</S>"), CliXmlFrameKind.Malformed, CliXmlDiagnosticCode.InvalidXml);

string interrupted = "#< CLIXML\n<Objs><S>early</S></Objs\n<X/>\n" + captured;
var combined = Decode(captured + "\n" + interrupted);
if (combined.Frames.Count != 3 || combined.Frames[0].Records[0].DisplayText != error.DisplayText ||
    combined.Frames[1].Kind != CliXmlFrameKind.PlainText ||
    combined.Frames[2].Kind != CliXmlFrameKind.Malformed || combined.Frames[2].DiagnosticCode != CliXmlDiagnosticCode.IncompleteEnvelope ||
    combined.Frames[2].Start != captured.Length + 1 || combined.Frames[2].Length != interrupted.Length)
    throw new InvalidOperationException("An interrupted closing tag exposed part of the damaged remainder.");

var mixed = captured.Replace("<S S=\"Error\">", "direct text<S S=\"Error\">");
var unsupported = Decode(mixed);
if (unsupported.Frames.Count != 2 || unsupported.Frames[0].Kind != CliXmlFrameKind.Unsupported ||
    unsupported.Frames[0].DiagnosticCode != CliXmlDiagnosticCode.UnsupportedEnvelope ||
    unsupported.Frames[1].Kind != CliXmlFrameKind.PlainText || unsupported.Frames[1].Start != trailer.Start + "direct text".Length)
    throw new InvalidOperationException("Root character data was lost.");

var unknown = CheckSingle(Wrap("<Ref RefId='0'/>"), CliXmlFrameKind.Clixml).Records;
if (unknown.Count != 1 || unknown[0].Disposition != CliXmlRecordDisposition.Unsupported ||
    unknown[0].DiagnosticCode != CliXmlDiagnosticCode.UnsupportedRecord || unknown[0].DisplayText != null)
    throw new InvalidOperationException("Unexpected projection of an unsupported record.");

var budget = new CliXmlDecodeOptions(maxInputCodeUnits: 2);
CheckSingle("😀", CliXmlFrameKind.PlainText, options: budget);
CheckSingle("😀x", CliXmlFrameKind.LimitExceeded, CliXmlDiagnosticCode.InputLimit, budget);
string maximum = new string('x', 4194304);
CheckSingle(maximum, CliXmlFrameKind.PlainText);
CheckSingle(maximum + "x", CliXmlFrameKind.LimitExceeded, CliXmlDiagnosticCode.InputLimit);

string nested = Repeat("<d>", 62) + "<S/>" + Repeat("</d>", 62);
CheckSingle(Wrap(nested), CliXmlFrameKind.Clixml);
CheckSingle(Wrap("<d>" + nested + "</d>"), CliXmlFrameKind.LimitExceeded, CliXmlDiagnosticCode.DepthLimit);

string records = Repeat("<S/>", 32768);
if (CheckSingle(Wrap(records), CliXmlFrameKind.Clixml).Records.Count != 32768)
    throw new InvalidOperationException("Record boundary rejected.");
CheckSingle(Wrap(records + "<S/>"), CliXmlFrameKind.LimitExceeded, CliXmlDiagnosticCode.RecordLimit);

string envelopes = Repeat(Wrap(""), 4096);
var full = Decode(envelopes);
var over = Decode(envelopes + Wrap(""));
if (full.Frames.Count != 4096 || over.Frames.Count != 4097 ||
    full.Frames[4095].Kind != CliXmlFrameKind.Clixml || over.Frames[4095].Kind != CliXmlFrameKind.Clixml ||
    over.Frames[4096].Kind != CliXmlFrameKind.LimitExceeded || over.Frames[4096].Start != envelopes.Length ||
    over.Frames[4096].DiagnosticCode != CliXmlDiagnosticCode.EnvelopeLimit)
    throw new InvalidOperationException("Incorrect envelope boundary.");
Console.WriteLine("Passed quick start, malformed and unsupported captures, four limits and exact range reconstruction.");

var framework = (System.Runtime.Versioning.TargetFrameworkAttribute)Attribute.GetCustomAttribute(
    typeof(CliXmlDecoder).Assembly, typeof(System.Runtime.Versioning.TargetFrameworkAttribute));
if (framework?.FrameworkName != args[0])
    throw new InvalidOperationException("Unexpected library asset: " + framework?.FrameworkName);
Console.WriteLine(framework.FrameworkName);
var runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;
var process = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture;
Console.WriteLine($"{AppContext.TargetFrameworkName} on {runtime}, process {process}");
#if NET481
if (AppContext.TargetFrameworkName != ".NETFramework,Version=v4.8.1" ||
    !runtime.StartsWith(".NET Framework ", StringComparison.Ordinal) ||
    process != System.Runtime.InteropServices.Architecture.X64)
    throw new InvalidOperationException("Expected a .NET Framework 4.8.1 x64 consumer.");
#elif NET10_0
if (Environment.Version.Major != 10) throw new InvalidOperationException("Expected .NET 10.");
#elif NET11_0
if (Environment.Version.Major != 11) throw new InvalidOperationException("Expected .NET 11.");
#endif

var location = typeof(CliXmlDecoder).Assembly.Location;
using (var stream = System.IO.File.OpenRead(location))
using (var hash = System.Security.Cryptography.SHA256.Create())
{
    var digest = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "");
    Console.WriteLine($"Loaded {location}");
    Console.WriteLine($"Loaded DLL SHA-256 {digest}");
    if (args[1] != "trimmed" && digest != args[1])
    {
        Console.Error.WriteLine("Loaded DLL differs from the package asset.");
        return 1;
    }
}
return 0;

static string Wrap(string body) =>
    "#< CLIXML\n<Objs xmlns='http://schemas.microsoft.com/powershell/2004/04' Version='1.1.0.1'>" + body + "</Objs>";

static string Repeat(string part, int count) => string.Concat(System.Linq.Enumerable.Repeat(part, count));

static CliXmlFrame CheckSingle(string input, CliXmlFrameKind kind, CliXmlDiagnosticCode code = CliXmlDiagnosticCode.None,
    CliXmlDecodeOptions options = null)
{
    var frames = Decode(input, options).Frames;
    if (frames.Count != 1 || frames[0].Kind != kind || frames[0].DiagnosticCode != code)
        throw new InvalidOperationException($"Expected one {kind} frame with diagnostic {code}.");
    return frames[0];
}

static CliXmlDocument Decode(string input, CliXmlDecodeOptions options = null)
{
    var result = CliXmlDecoder.Decode(input, options);
    CheckRanges(input, result);
    return result;
}

static void CheckRanges(string input, CliXmlDocument result)
{
    var original = new System.Text.StringBuilder(input.Length);
    foreach (var frame in result.Frames)
    {
        if (frame.Start != original.Length || frame.Length <= 0 || frame.Length > input.Length - frame.Start ||
            (frame.Kind != CliXmlFrameKind.Clixml && frame.Records.Count != 0))
            throw new InvalidOperationException("Invalid frame range or unexpected partial records.");
        original.Append(result.Input, frame.Start, frame.Length);
    }
    if (!ReferenceEquals(input, result.Input) || original.ToString() != input)
        throw new InvalidOperationException("Frame ranges did not reconstruct the original capture.");
}
