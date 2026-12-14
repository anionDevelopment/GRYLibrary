# Tasks

## 1. Rotation and retention

- [x] 1.1 Add the properties `RotationInterval` and `RetentionOfRotatedLogFilesInDays` to `LogFile`.
- [x] 1.2 Add `LogFileRotator` (rotation by renaming with a timestamp in the name, removal of expired rotated log-files at most once per day) and use it in `LogFile.Flush` before the content is written.

## 2. Verification and documentation

- [x] 2.1 Add `LogFileRotatorTests` which cover the scenarios of the `logging`-spec.
- [x] 2.2 Describe the rotation in the reference-article `GRYLog.md` and add the changelog-entry.

## 3. Full verification

- [ ] 3.1 Run the repository's build-, test- and linting-pipeline and verify that all tests are green.

## Workflow follow-up

- Archive this change after review.
- Downstream (OpenDMS, ConSurv, TRM): switch on the daily rotation and the retention in the log-configurations and add a configuration-file-migration for existing installations; requires the release of this change.
