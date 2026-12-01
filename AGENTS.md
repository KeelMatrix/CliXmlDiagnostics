# Working on CliXmlDiagnostics

The public library and API baselines are under `src/KeelMatrix.CliXmlDiagnostics`. Start with the [decoder contract](docs/decoding.md) and the focused tests in `tests/CliXmlDiagnostics.Tests`. The scanner delimits input ranges, the XML reader validates each envelope, and the projector selects literal fields. Preserve that ordering and keep the original string available for every outcome.

Run the nearest test first. Use the [contributor checks](CONTRIBUTING.md) after a change affects framing, projections or package contents. Update the API baseline and the user-facing contract together for public API changes. Keep unrelated output out of commits.
