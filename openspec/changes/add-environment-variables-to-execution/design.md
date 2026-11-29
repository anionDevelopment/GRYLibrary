# Design

## Context

See proposal.md - Why. `ExternalProgramExecutor` builds a `ProcessStartInfo` with `UseShellExecute = false` and never touches its `Environment`, so the child inherits the executor's environment unchanged. The detached path (added by the `add-detached-async-execution` change) bypasses `ProcessStartInfo` and uses native process-creation: on Windows `CreateProcessW` with `lpEnvironment = IntPtr.Zero` (inherit), on Linux/macOS `posix_spawn` with an `envp` built from the current environment.

## Goals / Non-Goals

**Goals:**
- Let a caller define environment-variables that are applied, additively, to the started child-process in all three waiting-states.

**Non-Goals:**
- Removing or clearing inherited variables (only define/override is supported).
- Changing the executor's own process environment.
- Rendering the new variables in `CreateEpewArgumentString` (that helper already omits several arguments and is out of scope here).

## Decisions

### Decision 1: `EnvironmentVariables` on the configuration

Add `public IDictionary<string, string> EnvironmentVariables { get; set; } = new Dictionary<string, string>();` to `ExternalProgramExecutorConfiguration`. An empty map keeps today's behavior exactly. The map is applied as define/override on top of the inherited environment, which matches the "mitgeben" semantics and avoids the risk of dropping variables the child needs.

### Decision 2: Owned/synchronous path uses `ProcessStartInfo.Environment`

`ProcessStartInfo.Environment` is pre-populated by .NET with the current process environment. The implementation sets each configured entry (`StartInfo.Environment[key] = value`), which gives the merge semantics for free and works identically on all platforms for the owned and synchronous paths.

### Decision 3: Detached path merges into the native environment

The `IDetachedProcessStarter` contract gains the caller-defined variables.
- **Windows** (`WindowsDetachedProcessStarter`): when variables are defined, build the full child environment (current process environment merged with the overrides) as a double-null-terminated Unicode block and pass it as `lpEnvironment`, adding `CREATE_UNICODE_ENVIRONMENT` to the creation-flags. When no variables are defined, keep passing `IntPtr.Zero` (inherit) so the existing behavior is unchanged.
- **Linux/macOS** (`UnixDetachedProcessStarter`): the `envp` is already built from the current environment; the overrides are merged into that map before the vector is built.

Rationale: a native environment-block/`envp` is the only way to influence a detached process's environment, because the detached path does not go through `ProcessStartInfo`. Building the Windows block only when needed keeps the no-variable case byte-for-byte as before.

### Decision 4: epew CLI-option

`epew` gets an optional, repeatable option `--EnvironmentVariable` (a sequence of `KEY=VALUE` strings). Each entry is split on the first `=`; the key must be non-empty. The parsed pairs are put into `ExternalProgramExecutorConfiguration.EnvironmentVariables`. The option is long-name only to keep environment-variable definitions explicit and to avoid clashing with the already-used single-character option-names.

## Risks / Trade-offs

- [Malformed `KEY=VALUE` input in epew] → epew validates that each entry contains `=` and a non-empty key, and fails with a clear message otherwise.
- [Windows environment-block encoding mistakes] → Build the block from the merged map with explicit `KEY=VALUE\0` entries and a final terminating null, set `CREATE_UNICODE_ENVIRONMENT`, and cover it with a Windows test that reads a defined variable back from the child-process.
- [Duplicate or case-different keys] → On Windows environment-variable names are case-insensitive, on Unix case-sensitive; the implementation follows each platform's native behavior rather than inventing its own normalization.
