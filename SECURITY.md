# Security Policy

## Reporting a Vulnerability

Send a private report to keelmatrix@gmail.com or use a private GitHub security advisory. Include the package version, runtime, expected and observed behavior, impact and a minimal synthetic reproduction. Keep vulnerabilities, credentials and production captures out of public issues. Ordinary usage questions and non-sensitive bugs can use the issue tracker.

## Supported Versions

Reports for the latest released line receive priority. Handling of other versions is best effort.

## Handling untrusted captures

The decoder prohibits DTDs and external XML resolution. It interprets a bounded set of literal fields, with no payload-selected type construction, PowerShell execution, file access or network access. Matching XML can be written by any producer. A stream label or diagnostic message provides no proof of origin or command success.

Apply capture-size limits when collecting output. Decode also enforces limits on UTF-16 length, XML depth, envelopes and records. Treat both the preserved input and display literals as untrusted. Escape for the destination context and redact sensitive data before persisting or sharing. [Decoder contract](docs/decoding.md) · [Privacy](PRIVACY.md)
