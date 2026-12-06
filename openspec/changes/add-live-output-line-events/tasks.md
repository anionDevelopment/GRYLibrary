# Tasks

## 1. Events on the executor

- [x] 1.1 Add the `OutputLineReceivedHandler` delegate and the `StandardOutputLineReceivedEvent` and `StandardErrorLineReceivedEvent` events (with XML-doc that describes form, thread-safety and scope) to `ExternalProgramExecutor`.
- [x] 1.2 Raise `StandardOutputLineReceivedEvent` in `EnqueueInformation` and `StandardErrorLineReceivedEvent` in `EnqueueError`, after the line was added to the collected output and outside the execution-lock.

## 2. Verification

- [x] 2.1 Add an integration-test verifying that the standard-output-line event is raised once per line, in order, and that the reported lines equal `AllStdOutLines`. (Verified: `TestStandardOutputLineReceivedEventIsRaisedForEachLine` passes on Windows.)
- [x] 2.2 Bump the `GRYLibrary` version from `2.1.14` to `2.1.15` so consumers can reference the new API.

## 3. Full verification

- [ ] 3.1 Run the repository's build-, test- and linting-pipeline and verify the `external-program-execution` specs are satisfied and all tests are green.

## Workflow follow-up

- Archive this change after review.
- Downstream (`epew`-repository): subscribe to the new events to write the `-o`/`-e` output-files incrementally; this resolves the reported "output-file written only at the end"-limitation and requires `epew` to reference `GRYLibrary 2.1.15`.
