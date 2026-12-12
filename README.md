# KeelMatrix.CliXmlDiagnostics

![Status: Unreleased](https://img.shields.io/badge/Status-Unreleased-yellow)

Decode captured PowerShell CLIXML diagnostics and preserve adjacent ordinary text without hosting PowerShell.

Use this .NET library when an installer, build host or support tool receives a PowerShell CLIXML stderr capture mixed with native output, such as a PsExec trailer. Each frame points into the original string, including data the decoder could not interpret.

> [!IMPORTANT]
> This project is currently under active development and has not yet
> been released. The NuGet package is not available at this time.
> Installation instructions are provided in anticipation of the first
> public release.

## Installation (Coming Soon)

```sh
dotnet add package KeelMatrix.CliXmlDiagnostics --version 0.1.0
```

## Quick Start

```csharp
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
```

The first frame contains an Error record with the display text `Operation failed` followed by CRLF. The second retains the newline and native trailer exactly.

## Reading a capture

Call `CliXmlDecoder.Decode(input, options, cancellationToken)` on each captured stream separately. Frames partition the entire input in order. Inspect the original text with `document.Input.Substring(frame.Start, frame.Length)`. An unsupported record still has an ordinal and stream information. Its containing frame gives you the original XML.

The result retains the input until you release the document. Captures may contain secrets, HTML or terminal controls. Choose how to redact and escape text for your display context. The decoder performs all processing in memory. [Decoder contract](docs/decoding.md) · [Privacy](PRIVACY.md) · [Security policy](SECURITY.md)

## Compatibility

Both assemblies in 0.1.0 (`net8.0` and `netstandard2.0`) passed package-consumer tests on .NET 10 and 11 on Windows Server 2025 x64, Ubuntu 24.04 x64 and macOS 15 arm64. On .NET Framework 4.8.1, NuGet selected `netstandard2.0` on Windows Server 2025 x64 and Windows 10 x64. Windows 11 x64 compatibility is inferred from those tests. A native Windows 11 x64 run remains unverified. Windows PowerShell 5.1 and PowerShell 7 can produce captures. Consumers need no PowerShell installation. [Tested versions, asset selection and compatibility limits](docs/decoding.md#compatibility-across-versions)

## Troubleshooting

- **An entire capture is plain text.** Check whether the producer wrote the exact marker on its own line. Already-readable native output needs no conversion.
- **A frame is malformed or unsupported.** Inspect its original range. An interrupted opening or closing tag, or a closing tag without an opening root, leaves one malformed frame from its marker to the end of the capture. Only earlier completed frames can contribute records. A fully delimited invalid envelope permits decoding to resume. Meaningful text directly between root children makes the whole delimited envelope unsupported. For an incomplete envelope, recover a complete capture from the producer if possible.
- **A record has no display text.** Inspect its disposition and raw stream label. Unknown streams, references and ambiguous object layouts stay available in the original frame.
- **A limit was reached.** Check the frame diagnostic and the caller's configured limits. Bound capture size at its source. Splitting in the middle of an envelope can make both pieces undecodable.

If you control the producer and only need plain text, select plain output there. For PowerShell object graphs and reference resolution, use a PowerShell serializer.

## License

[MIT License](LICENSE)
