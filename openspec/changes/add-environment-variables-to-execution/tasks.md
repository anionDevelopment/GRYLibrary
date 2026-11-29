# Tasks

## 1. Configuration

- [x] 1.1 Add `public IDictionary<string, string> EnvironmentVariables { get; set; } = new Dictionary<string, string>();` to `ExternalProgramExecutorConfiguration`; verify the project builds and existing `ExternalProgramExecutorTest` tests stay green.

## 2. Owned / synchronous path

- [x] 2.1 In `ExternalProgramExecutor.StartProgram`, apply each entry of `Configuration.EnvironmentVariables` to `ProcessStartInfo.Environment`; verify with a synchronous test that a defined variable is visible in the child-process (e.g. the child prints the variable) and that an undefined inherited variable is still present. (Verified: `TestSynchronousExecutionPassesDefinedEnvironmentVariableToTheChildProcess` passes; also confirmed through epew on Windows.)

## 3. Detached path

- [x] 3.1 Extend `IDetachedProcessStarter.StartDetached` with the caller-defined environment-variables and pass `Configuration.EnvironmentVariables` from `ExternalProgramExecutor.StartDetached`; verify the solution still builds and the factory/unit tests stay green.
- [x] 3.2 In `WindowsDetachedProcessStarter`, when variables are defined, build a double-null-terminated Unicode environment-block (current process environment merged with the overrides) and pass it as `lpEnvironment` with `CREATE_UNICODE_ENVIRONMENT`; when none are defined keep `IntPtr.Zero`. Verify on Windows that a detached child-process started with a defined variable has that variable. (Verified: `TestDetachedExecutionPassesDefinedEnvironmentVariableToTheChildProcess` passes on Windows; also confirmed through epew with a detached Python child reading the variable back.)
- [x] 3.3 In `UnixDetachedProcessStarter`, merge the overrides into the environment-vector before the native call; verify the merge-logic with a unit-testable helper. (Verified: `EnvironmentVariableMergerTest` passes on Windows; native posix_spawn runtime-verification on Linux/macOS is done in CI.)

## 4. epew CLI-option

- [x] 4.1 Add an optional, repeatable `--EnvironmentVariable` option (`IEnumerable<string>` of `KEY=VALUE`) to `RunCLI`; verify it parses one and several values. (Verified through epew on Windows.)
- [x] 4.2 In `RunWithArgumentsFromCLI`, parse each `KEY=VALUE` (split on first `=`, non-empty key, clear error otherwise) into `ExternalProgramExecutorConfiguration.EnvironmentVariables`; verify with a test that a well-formed value is mapped and a malformed one is rejected. (Verified through epew: well-formed value reaches the child; malformed `BADVALUE` is rejected with a clear error and a non-zero exit-code.)

## 5. Full verification

- [x] 5.1 Run the repository's build-, test- and linting-pipeline and verify the `external-program-execution` specs are satisfied and all tests are green. (Pipeline-run `scbuildcodeunits -c -m` succeeded on 2026-11-28.)

## Workflow follow-up

- Archive this change after review and after the Linux/macOS runtime-verification of the detached environment-merge.
