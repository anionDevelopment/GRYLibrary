# Proposal

## Why

The log-file-target of GRYLog (`LogFile`) can only rotate its log-file because of its size (`MaxLogFileSizeInBytes`, switched off by default) and it never removes a rotated log-file. Applications which use it therefore either write one log-file which grows without limit or collect rotated log-files forever. Applications whose logs are shipped to a central log-server (for example with Filebeat) need a bounded local log-folder, and the rotation must not lose log-entries for the log-shipper.

## What Changes

- Add `LogFile.RotationInterval` (a nullable time-span, default `null`): the length of the periods of time which get their own log-file. The periods are aligned to UTC, so with one day the log-file is rotated when its last content was written on an earlier day (UTC). `null` means no time-based rotation.
- Add `LogFile.RetentionOfRotatedLogFilesInDays`: rotated log-files are removed this amount of days after their last content was written (`0`: never).
- Rotate before a log-entry is written instead of afterwards.
- Name a rotated log-file `<name>.archive.<timestamp in UTC><extension>` instead of `<name>.archive.<counter>.log`, which removes the search for the next free counter.
- Both new properties are switched off by default, so existing consumers keep their behavior except for the name of a rotated log-file.

## Capabilities

### New Capabilities

- `logging`: rotation and retention of the log-file of the log-file-target of GRYLog.

### Modified Capabilities
<!-- none -->

## Impact

- Code: `GRYLibrary/GRYLibrary/Logging/GRYLogger/ConcreteLogTargets/LogFile.cs`, new `LogFileRotator.cs`.
- Tests: `GRYLibrary/GRYLibraryTests/Testcases/LogFileRotatorTests.cs`.
- Reference: `GRYLibrary/Other/Reference/ReferenceContent/Articles/GRYLog.md`.
- Downstream: applications can switch on a daily rotation and the retention in their log-configurations; a persisted configuration-file of an existing installation needs a configuration-file-migration for that.
