# Changelog

This changelog records user-visible changes to the CLIXML decoder.

## [Unreleased]

## [0.1.0] - 2026-12-13

### Added

- Read diagnostic messages and stream labels from captured PowerShell CLIXML without installing or hosting PowerShell.
- Reconstruct the entire capture from ordered frame ranges, including ordinary output, malformed XML and unsupported records.
- Limit input length, XML depth, envelope count and record count per call, or cancel decoding without receiving a partial document.
- Use the library on [.NET 10, .NET 11 and .NET Framework 4.8.1](https://github.com/KeelMatrix/CliXmlDiagnostics/blob/main/docs/decoding.md#compatibility-across-versions), with Windows 11 x64 compatibility inferred from tests on Windows Server 2025 x64 and Windows 10 x64.
