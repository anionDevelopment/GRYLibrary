# Proposal

## Why

`ExternalProgramExecutor` starts the external process with the environment it inherits from the executor's own process; there is no way to define additional environment-variables for the started process. Callers who need a specific variable for the child-process (for example `PYTHONUTF8=1`) currently have to change the environment of the whole executor-process, which is a global side-effect. `epew` exposes the executor but can therefore not offer per-call environment-variables either.

## What Changes

- Add an `EnvironmentVariables` property (a string-to-string map, default empty) to `ExternalProgramExecutorConfiguration`.
- Apply these variables to the **started child-process** on top of the inherited environment: a variable defines a new entry or overrides an inherited one with the same name; variables not listed stay inherited unchanged. This applies to all waiting-states (synchronous, owned asynchronous and detached).
  - Owned/synchronous path: set them on `ProcessStartInfo.Environment`.
  - Detached path: merge them into the environment passed to the native process-creation (Windows: a Unicode environment-block for `CreateProcessW`; Linux/macOS: the `envp` of `posix_spawn`).
- Add an optional, repeatable `epew` CLI-option to define environment-variables as `KEY=VALUE` (implemented in the `epew`-repository).

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `external-program-execution`: Add that the executor can pass caller-defined environment-variables to the started child-process (additive to the inherited environment).

## Impact

- Code: `GRYLibrary/GRYLibrary/ExecutePrograms/ExternalProgramExecutorConfiguration.cs` (new property), `GRYLibrary/GRYLibrary/ExecutePrograms/ExternalProgramExecutor.cs` (apply to `ProcessStartInfo.Environment`), `GRYLibrary/GRYLibrary/ExecutePrograms/Detached/*` (pass/merge environment into native creation; `WindowsDetachedProcessStarter` gains a Unicode environment-block, `UnixDetachedProcessStarter` merges into `envp`).
- Tests: `GRYLibrary/GRYLibraryTests/Testcases/ExternalProgramExecutorTest.cs`.
- Downstream: the `epew`-repository adds the CLI-option and maps it onto `EnvironmentVariables`.
