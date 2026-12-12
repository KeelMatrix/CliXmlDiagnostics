# Changelog

This changelog records user-visible changes to the CLIXML decoder.

## [Unreleased]

### Added

- Decode captured PowerShell diagnostic literals with their stream labels. Inspect native output, incomplete remainders and unsupported content through exact ranges in the original capture.
- Keep earlier records when a tag is interrupted. The damaged envelope and all following text share one inspectable range with zero records. Decoding continues after a fully delimited invalid envelope.
- Limit input size, nesting, envelopes and records per call, with cancellation support.
- Use either assembly on .NET 10 and 11 on Windows Server x64, Ubuntu x64 and macOS arm64, or the .NET Standard assembly on .NET Framework 4.8.1 (tested on Windows Server 2025 x64 and Windows 10 x64). Windows 11 x64 remains unverified. [Tested environments](docs/decoding.md#compatibility-across-versions)
