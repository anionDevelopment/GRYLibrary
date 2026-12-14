# Spec Delta

## ADDED Requirements

### Requirement: The log-file-target rotates its log-file by renaming it

The log-file-target of GRYLog SHALL rotate its log-file by renaming it to `<name>.archive.<timestamp in UTC><extension>` in the same folder. Its content SHALL NOT be copied or truncated.

#### Scenario: Rotated log-file contains the complete content

- **WHEN** the log-file is rotated
- **THEN** the log-file is renamed to `<name>.archive.<timestamp in UTC><extension>` in the same folder with its complete content

### Requirement: The log-file-target rotates its log-file only when a rotation-condition is fulfilled

The log-file-target of GRYLog SHALL rotate its log-file before a log-entry is written when the log-file is not empty and either its size exceeds the configured maximal size (if a maximal size is configured) or, if a rotation-interval is configured, its last content was written in an earlier rotation-period.

#### Scenario: Empty log-file is not rotated

- **WHEN** a log-entry is written to an empty log-file
- **THEN** no rotated log-file is created

#### Scenario: Daily rotation

- **WHEN** the rotation-interval is one day and a log-entry is written to a log-file whose last content was written on an earlier day in UTC
- **THEN** the existing log-file is renamed to a rotated log-file with its complete content, and the new log-entry is the only content of the log-file

#### Scenario: No rotation on the same day

- **WHEN** the rotation-interval is one day and a log-entry is written to a log-file whose last content was written on the same day in UTC
- **THEN** the log-entry is appended to the log-file and no rotated log-file is created

#### Scenario: Rotation because of the size

- **WHEN** a maximal size is configured and a log-entry is written to a log-file which is larger than the maximal size
- **THEN** the existing log-file is renamed to a rotated log-file before the log-entry is written

#### Scenario: Rotation is switched off by default

- **WHEN** no maximal size is configured and the rotation-interval is `null`
- **THEN** the log-file is never rotated

### Requirement: The rotation-periods are aligned to UTC

The rotation-periods SHALL have the length of the rotation-interval and SHALL be aligned to UTC.

#### Scenario: Daily rotation-period begins at midnight in UTC

- **WHEN** the rotation-interval is one day
- **THEN** a new rotation-period begins at every midnight in UTC

### Requirement: The log-file-target removes rotated log-files after the retention-period

If a retention-period is configured, the log-file-target of GRYLog SHALL remove the rotated log-files of its log-file whose last content was written longer ago than the retention-period. It SHALL NOT remove any other file, and it SHALL NOT remove any file when no retention-period is configured.

#### Scenario: An expired rotated log-file is removed

- **WHEN** a retention-period of 7 days is configured and a rotated log-file of the log-file was written the last time 8 days ago
- **THEN** this rotated log-file is removed

#### Scenario: A rotated log-file within the retention-period is kept

- **WHEN** a retention-period of 7 days is configured and a rotated log-file of the log-file was written the last time 6 days ago
- **THEN** this rotated log-file is kept

#### Scenario: Other files are kept

- **WHEN** a retention-period is configured and the folder contains old files which are not rotated log-files of the log-file
- **THEN** these files are kept

#### Scenario: No retention-period

- **WHEN** no retention-period is configured
- **THEN** no rotated log-file is removed
