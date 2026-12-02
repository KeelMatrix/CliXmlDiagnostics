# Changelog

This changelog records user-visible changes to the CLIXML decoder.

## [Unreleased]

### Added

- Decode captured PowerShell diagnostic literals with their stream labels. Inspect native output, incomplete remainders and unsupported content through exact ranges in the original capture.
- Limit input size, nesting, envelopes and records per call, with cancellation support.
