# Testing Strategy

## Test Tiers

1. **Unit Tests (`tests/TextTests.cs`, `tests/FinopsAcceptanceTests.cs`)**: Verify exact hand-calculated decimal costs, parser validation boundaries, exception hierarchy (`LlmFinopsException`, `BlankInputException`), and CLI argument handling.
2. **Property Tests (`tests/TextPropertiesTests.cs`)**: Use FsCheck (`[Property]`) to verify text normalization and exact decimal cost invariants across generated inputs.
3. **End-to-End Fixture Tests (`tests/FinopsAcceptanceTests.cs`)**: Materialize fixtures from `tests/fixtures/` into isolated temporary directories and verify positive and negative cases for every rule (`SK032-R01` through `SK032-R06`), byte-identical output across repeated runs, and exit codes `0`, `1`, and `2`.
