# KeelMatrix.CliXmlDiagnostics

Decode captured PowerShell CLIXML diagnostics and preserve adjacent ordinary text without hosting PowerShell.

## Install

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

The literal Error message ends in CRLF. The native trailer is accessible through the next frame's range. Frame offsets count UTF-16 code units in the same string you passed to `Decode`. Unsupported records have a null display value. Inspect the containing frame to see the original data.

The library operates synchronously in memory, with bounded input, XML depth, envelope count and record count. It exposes literal text including control characters. Apply your host's display escaping and redaction before showing untrusted captures.

Both packaged assemblies (`net8.0` and `netstandard2.0`) passed on .NET 10 and 11 on Windows Server 2025 x64, Ubuntu 24.04 x64 and macOS 15 arm64. Neither requires PowerShell. On .NET Framework 4.8.1, NuGet selected `netstandard2.0` on Windows Server 2025 x64 and Windows 10 x64. Windows 11 x64 compatibility is inferred from those tests. We did not test 0.1.0 directly on Windows 11 x64. [Tested versions and compatibility limits](https://github.com/KeelMatrix/CliXmlDiagnostics/blob/main/docs/decoding.md#compatibility-across-versions)

An interrupted opening or closing tag, or a closing tag before a root opens, keeps the entire remainder in one malformed frame with zero records. Earlier records remain available. Decoding resumes after a fully delimited invalid envelope. Significant text directly inside a root makes that envelope unsupported. Inspect the frame range for the original content.

[0.1.0 decoder contract, runtime targets and limits](https://github.com/KeelMatrix/CliXmlDiagnostics/blob/main/docs/decoding.md) · [Troubleshooting](https://github.com/KeelMatrix/CliXmlDiagnostics#troubleshooting) · [MIT license](https://github.com/KeelMatrix/CliXmlDiagnostics/blob/main/LICENSE)
