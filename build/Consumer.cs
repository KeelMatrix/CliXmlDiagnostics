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

if (error.DisplayText != "Operation failed\r\n" || error.StreamKind != CliXmlStreamKind.Error ||
    trailer.Kind != CliXmlFrameKind.PlainText || document.Input.Substring(trailer.Start) != "\nNative trailer")
    throw new InvalidOperationException("Unexpected quick-start output.");

var missing = CliXmlDecoder.Decode("#< CLIXML\n<Objs>");
if (missing.Frames.Count != 1 || missing.Frames[0].DiagnosticCode != CliXmlDiagnosticCode.IncompleteEnvelope ||
    missing.Frames[0].Length != missing.Input.Length)
    throw new InvalidOperationException("Incomplete capture lost.");

var bounded = CliXmlDecoder.Decode("😀", new CliXmlDecodeOptions(maxInputCodeUnits: 1));
if (bounded.Frames[0].DiagnosticCode != CliXmlDiagnosticCode.InputLimit || bounded.Frames[0].Length != 2)
    throw new InvalidOperationException("Incorrect input budget.");

var orphan = "#< CLIXML\n</Obj>" + captured;
var damaged = CliXmlDecoder.Decode(orphan);
if (damaged.Input != orphan || damaged.Frames.Count != 1 ||
    damaged.Frames[0].DiagnosticCode != CliXmlDiagnosticCode.IncompleteEnvelope ||
    damaged.Frames[0].Start != 0 || damaged.Frames[0].Length != orphan.Length || damaged.Frames[0].Records.Count != 0)
    throw new InvalidOperationException("An orphan close ended the damaged capture.");

var mixed = captured.Replace("<S S=\"Error\">", "direct text<S S=\"Error\">");
var unsupported = CliXmlDecoder.Decode(mixed);
if (unsupported.Frames[0].DiagnosticCode != CliXmlDiagnosticCode.UnsupportedEnvelope ||
    unsupported.Frames[0].Records.Count != 0 || unsupported.Frames[1].Start != trailer.Start + "direct text".Length)
    throw new InvalidOperationException("Root character data was lost.");

var framework = (System.Runtime.Versioning.TargetFrameworkAttribute)Attribute.GetCustomAttribute(
    typeof(CliXmlDecoder).Assembly, typeof(System.Runtime.Versioning.TargetFrameworkAttribute));
if (framework?.FrameworkName != args[0])
    throw new InvalidOperationException("Unexpected library asset: " + framework?.FrameworkName);
Console.WriteLine(framework.FrameworkName);
Console.WriteLine(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription + " " +
    System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture);
using (var stream = System.IO.File.OpenRead(typeof(CliXmlDecoder).Assembly.Location))
using (var hash = System.Security.Cryptography.SHA256.Create())
    Console.WriteLine("Loaded DLL SHA-256 " + BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant());
