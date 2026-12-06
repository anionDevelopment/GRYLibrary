# Proposal

## Why

`ExternalProgramExecutor` collects the output of the executed program internally and only exposes it as a whole (`AllStdOutLines` / `AllStdErrLines`) after the execution has finished. The only existing public event, `ExecutionFinishedEvent`, is also raised only at the end. A caller that wants to process the output while the program is still running (for example to write it to a file incrementally, so the file can be observed live) therefore has no hook to attach to. `epew` consequently can only write its `-o`/`-e` output-files once the program has terminated.

## What Changes

- Add two public events to `ExternalProgramExecutor`, raised for each received output-line while the program is still running:
  - `StandardOutputLineReceivedEvent` for lines on the standard-output-stream.
  - `StandardErrorLineReceivedEvent` for lines on the standard-error-stream.
- Each event passes the line in the same normalized form in which it is also added to `AllStdOutLines` / `AllStdErrLines` (trimmed; empty lines skipped), so the live content equals the final content.
- The change is purely additive and backward-compatible: no existing type, member or behavior changes; callers that do not subscribe are unaffected.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `external-program-execution`: Add that the executor raises a per-line event for the standard-output-stream and the standard-error-stream while the program is still running, so callers can process the output incrementally.

## Impact

- Code: `GRYLibrary/GRYLibrary/ExecutePrograms/ExternalProgramExecutor.cs` (two new events and their delegate; raised in `EnqueueInformation` / `EnqueueError`).
- Tests: `GRYLibrary/GRYLibraryTests/Testcases/ExternalProgramExecutorTest.cs`.
- Version: `GRYLibrary` bumped from `2.1.14` to `2.1.15` so the new API is available to consumers.
- Downstream: the `epew`-repository can subscribe to these events to write its `-o`/`-e` output-files incrementally (live) instead of only after termination.
