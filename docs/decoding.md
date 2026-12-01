# Decoder contract

`CliXmlDecoder.Decode(string input, CliXmlDecodeOptions? options = null, CancellationToken cancellationToken = default)` returns a `CliXmlDocument`. Calls are independent and can run concurrently. Options are immutable. A document retains the original string and exposes read-only frames and records.

## Frame boundaries

A marker consists of the exact characters `#< CLIXML` followed by CRLF, CR, LF or the end of input. It starts a line or immediately follows a complete envelope. One initial U+FEFF before a marker occupies its own plain-text range. All other text between envelopes remains plain text, including native trailers. Empty input yields zero frames. The decoder cannot establish who produced a marker or reconstruct the relative ordering of two separately captured streams.

Each frame starts at `Start` and spans `Length` UTF-16 code units. Concatenating those ranges in order reconstructs the input, including malformed text. The decoder stops at the root's closing delimiter, respecting XML declarations, quotes, comments and CDATA. A missing root end consumes the entire remainder. A delimited invalid XML document permits decoding to continue at its end.

| Frame kind | Diagnostic | Meaning |
| --- | --- | --- |
| PlainText | None | Ordinary text in the capture. |
| Clixml | None | An `Objs` root in namespace `http://schemas.microsoft.com/powershell/2004/04` with unqualified `Version="1.1.0.1"`. A prefix is optional. Empty roots have zero records. |
| Malformed | IncompleteEnvelope or InvalidXml | No complete root was found, or XML validation failed. DTDs are prohibited. |
| Unsupported | UnsupportedEnvelope | An unrecognized root, namespace or version. |
| LimitExceeded | InputLimit, DepthLimit, EnvelopeLimit or RecordLimit | The entire remaining range is accessible as original input. |

## Record projection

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
| MaxXmlDepth | 64 | Element levels, including the root |
| MaxEnvelopes | 4,096 | Marked envelopes across the capture |
| MaxRecords | 32,768 | Root-child elements across the capture |

Use the corresponding camel-case constructor arguments to lower any limit. All limits must be positive. An invalid value throws `ArgumentOutOfRangeException`. A null capture throws `ArgumentNullException`. Above the input limit the result contains a single frame. For other limits, completed earlier frames survive and the limiting envelope starts the final frame. It exposes no partial records.

Caller cancellation throws `OperationCanceledException` and discards the document. Cancellation is checked during framing, XML reading and record processing. Reading one bounded XML token may finish before cancellation is observed. Raw XML, exception messages and capture contents are never included in diagnostic codes.
