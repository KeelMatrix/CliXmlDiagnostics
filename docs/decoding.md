# Decoder contract for package 0.1.0

`CliXmlDecoder.Decode(string input, CliXmlDecodeOptions? options = null, CancellationToken cancellationToken = default)` returns a `CliXmlDocument`. Calls are independent and can run concurrently. Options are immutable. A document retains the original string and exposes read-only frames and records.

## Frame boundaries

A marker consists of the exact characters `#< CLIXML` followed by CRLF, CR, LF or the end of input. It starts a line or immediately follows a complete envelope. One initial U+FEFF before a marker occupies its own plain-text range. All other text between envelopes remains plain text, including native trailers. Empty input yields zero frames. The decoder cannot establish who produced a marker or reconstruct the relative ordering of two separately captured streams.

Each frame starts at `Start` and spans `Length` UTF-16 code units. Concatenating those ranges in order reconstructs the input, including malformed text. An opening, empty-element or closing tag must reach its own unquoted `>` before the next literal `<` or the end of input. A tag can span lines, and a quoted attribute can contain `>` or `&lt;`. A literal `<` interrupts the tag even inside a quoted value. Comments, CDATA, processing instructions and declarations have their own delimiters.

If a tag is interrupted, a closing tag has no opening root, or the root stays open, the frame extends from its marker to the end of input. Earlier frames keep their records. The damaged frame has none, even when a child is complete or a later marker appears. When the root has a complete boundary, XML validation applies to that range and decoding resumes after it.

| Frame kind | Diagnostic | Meaning |
| --- | --- | --- |
| PlainText | None | Ordinary text in the capture. |
| Clixml | None | An `Objs` root in namespace `http://schemas.microsoft.com/powershell/2004/04` with unqualified `Version="1.1.0.1"`. A prefix is optional. Empty roots have zero records. |
| Malformed | IncompleteEnvelope or InvalidXml | IncompleteEnvelope covers the remainder from its marker. InvalidXml covers a delimited root that failed validation, including one with a prohibited DTD. Both have zero records. |
| Unsupported | UnsupportedEnvelope | An unrecognized root, namespace or version, or significant character data directly inside the root. |
| LimitExceeded | InputLimit, DepthLimit, EnvelopeLimit or RecordLimit | The entire remaining range is accessible as original input. |

## Record projection

XML formatting whitespace (space, tab, CR and LF), comments and processing instructions between records are allowed. Other direct character data, including CDATA or character references containing a non-formatting character, makes the whole envelope unsupported. Its range remains available, its record list is empty, and decoding resumes after its closing delimiter.

Only direct child elements of the root become records. `Ordinal` starts at zero in each frame. `RawStreamName` contains the value of the unqualified `S` attribute or null if absent. The stream names Output, Error, Warning, Verbose, Debug, Information and Progress are matched ordinally ignoring case. Missing means Output. An unrecognized label produces an unsupported record with stream Unknown.

All names in these paths are elements in the protocol namespace. A literal leaf can contain text, whitespace, character references and CDATA, with no child elements.

| Record | ProjectionKind | Literal source |
| --- | --- | --- |
| S | String | Element content, including the empty string. |
| Obj | ObjectToString | Exactly one direct ToString child. |
| Obj on Progress | ProgressActivity | A unique MS/PR/AV path when ToString is absent. |
| Obj on Information | InformationMessage | A unique MS/S with unqualified N="MessageData" when ToString is absent. |

An invalid or repeated ToString prevents fallback. References, unknown elements, ambiguous paths and invalid literal shapes receive disposition Unsupported, diagnostic UnsupportedRecord, projection None and null DisplayText. A supported projection receives disposition Decoded and diagnostic None. Use the original frame range to inspect an unsupported record. Offsets for individual records are unavailable.

Literal decoding expands lowercase-x `_xHHHH_` tokens in one left-to-right pass. The four hexadecimal digits accept either case. For example, `_x005F_x0041_` yields the literal seven characters `_x0041_`. A valid UTF-16 surrogate pair is preserved. An unpaired surrogate produced by an escape makes the record unsupported. Whitespace, newlines and controls are significant. The host owns rendering, retention and redaction.

## Budgets and exceptions

| Option | Default and maximum | Unit |
| --- | ---: | --- |
| MaxInputCodeUnits | 4,194,304 | UTF-16 code units in the input string |
| MaxXmlDepth | 64 | Delimited element levels, including the root and empty elements |
| MaxEnvelopes | 4,096 | Marked envelopes across the capture |
| MaxRecords | 32,768 | Root-child elements across the capture |

Use the corresponding camel-case constructor arguments to lower any limit. All limits must be positive. An invalid value throws `ArgumentOutOfRangeException`. A null capture throws `ArgumentNullException`. Above the input limit the result contains a single frame. For other limits, completed earlier frames survive and the limiting envelope starts the final frame. It exposes no partial records.

Caller cancellation throws `OperationCanceledException` and discards the document. Cancellation is checked during framing, XML reading and record processing. Reading one bounded XML token may finish before cancellation is observed. Raw XML, exception messages and capture contents are never included in diagnostic codes.

## Compatibility across versions

Frame offsets, stream classification, literal projection, limit handling and fallback diagnostics are observable parts of the package contract. A change can affect a host even when the C# signatures stay the same. Changes to these behaviors and newly supported record shapes are checked against existing raw-range reconstruction and fallback fixtures. The changelog identifies affected inputs, outcomes and any migration needed. An unknown XML protocol version produces an unsupported frame until explicitly supported by a package version.

NuGet selects `net8.0` by default on .NET 10 and 11. The asset name indicates the API floor. These package tests ran the quick start and fallback cases in fresh consumers, first with the default assembly and then with an explicit reference to the package's `netstandard2.0` assembly.

| Tested operating system | Process architecture | Tested .NET runtimes |
| --- | --- | --- |
| Windows Server 2025 Datacenter, build 26100 | x64 | 10.0.16 and 11.0.1 |
| Ubuntu 24.04.5 | x64 | 10.0.16 and 11.0.1 |
| macOS 15.8.3 | arm64 | 10.0.16 and 11.0.1 |

The .NET Framework 4.8.1 consumer uses a normal package reference. NuGet selected `netstandard2.0` on Windows Server 2025 x64 (build 26100) and Windows 10 x64 (build 19045). Both passed. These results describe test hosts and do not extend their support lifetimes.

**Windows 11 x64 remains untested.** Compatibility is inferred from the shared [Framework 4.8.1 runtime](https://learn.microsoft.com/en-us/dotnet/framework/install/versions-and-dependencies#net-framework-481) and the managed XML and string operations exercised on those two hosts. Windows Server and Windows 11 can share a build number. The [Windows 11 package test](../CONTRIBUTING.md#windows-11-x64-package-test) checks the client edition, OS and process architectures, runtime and exact assembly loaded from the package.

Windows PowerShell 5.1 and PowerShell 7 can produce captures. Consumers need only the library and an appropriate runtime. A self-contained trimmed .NET 10 consumer passed the quick start and fallback checks on Ubuntu x64. Mobile, Unity, browser, general trimming and NativeAOT deployments are outside this qualification.
