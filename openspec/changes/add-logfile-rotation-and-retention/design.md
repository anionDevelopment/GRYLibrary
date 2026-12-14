# Design

## Decisions

- **Rotation by renaming, never by copying and truncating.** A log-shipper which follows a file by its identity reads a renamed file completely; copying and truncating can lose the lines which are written between the copy and the truncation. This is possible because the log-file-target does not keep the log-file open.
- **The rotation-interval is a nullable time-span, `null` means no time-based rotation.** A value which is not positive is rejected with an exception.
- **Stateless decision for the time-based rotation.** The time is divided into periods with the length of the rotation-interval, aligned to UTC, and the period of the last-write-time of the log-file is compared with the current period. So the rotation also happens when the application was not running at midnight, and no state has to be persisted.
- **The retention is based on the last-write-time of a rotated log-file.** Renaming keeps the last-write-time, so the retention-period starts with the last line of the file and every line is available for at least the retention-period.
- **Timestamp instead of counter in the name of a rotated log-file.** No search for a free name is required. When a rotated log-file with the same timestamp (milliseconds) already exists, the rotation is postponed to the next log-entry instead of searching for another name.
- **The removal of expired rotated log-files runs at most once per day** (and with the first log-entry after the start), because it enumerates the files of the folder.
- **Separate class `LogFileRotator`**, so that `LogFile` stays a small class and the rotation can be tested with a given moment and without a logger.
- **Both features are switched off by default** (`null`, `0`), because removing log-files of existing consumers without their decision would be a data-loss.

## Not part of this change

- Compression of rotated log-files.
