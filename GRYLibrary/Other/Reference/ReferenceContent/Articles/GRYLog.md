# GRYLog

## Description

GRYLog is a classical logger.

## Log-targets

Possible targets for log-entries are the console and a log-file.

## Log-level

GRYLog uses the [.NET-loglevel](https://learn.microsoft.com/de-de/dotnet/api/microsoft.extensions.logging.loglevel).
This means, usually you have a GRYLog-configuration which contains the following sequence:

```xml
<LogLevels>
    <LogLevel xmlns="clr-namespace:Microsoft.Extensions.Logging;assembly=Microsoft.Extensions.Logging.Abstractions">Information</LogLevel>
    <LogLevel xmlns="clr-namespace:Microsoft.Extensions.Logging;assembly=Microsoft.Extensions.Logging.Abstractions">Warning</LogLevel>
    <LogLevel xmlns="clr-namespace:Microsoft.Extensions.Logging;assembly=Microsoft.Extensions.Logging.Abstractions">Error</LogLevel>
    <LogLevel xmlns="clr-namespace:Microsoft.Extensions.Logging;assembly=Microsoft.Extensions.Logging.Abstractions">Critical</LogLevel>
</LogLevels>
```

There you can add entries in the `LogLevels`-section like the following example to enable more verbose logging:

```xml
<LogLevel xmlns="clr-namespace:Microsoft.Extensions.Logging;assembly=Microsoft.Extensions.Logging.Abstractions">Debug</LogLevel>
<LogLevel xmlns="clr-namespace:Microsoft.Extensions.Logging;assembly=Microsoft.Extensions.Logging.Abstractions">Trace</LogLevel>
```

## Rotation of the log-file

The log-file-target (`LogFile`) can rotate its log-file and remove the rotated log-files after a retention-period.
Both are switched off by default.

| Property                           | Meaning                                                                                                                      | Default |
| ---------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- | ------- |
| `MaxLogFileSizeInBytes`            | The log-file is rotated when it is larger than this size. `0`: no rotation because of the size.                              | `0`     |
| `RotationInterval`                 | Length of the periods of time which get their own log-file (a time-span). Not set (`null`): no rotation because of the time. | not set |
| `RetentionOfRotatedLogFilesInDays` | A rotated log-file is removed this amount of days after its last content was written. `0`: never removed.                    | `0`     |

Example of a log-file-target which is rotated daily and keeps the rotated log-files for 7 days:

```xml
<LogFile RotationInterval="P1D" RetentionOfRotatedLogFilesInDays="7" ...>
```

How it works:

- **Rotating means renaming.** `Server.log` is renamed to `Server.archive.<yyyyMMddTHHmmssfffZ>.log` (the moment of the rotation in UTC) and the next log-entry is written to a new `Server.log`. The content is never copied or truncated, so a log-shipper which follows a file by its identity (for example Filebeat) does not lose a line, as long as its file-pattern also matches the rotated log-files.
- **The rotation-periods are aligned to UTC.** With an interval of one day (`P1D`) the log-file is rotated when its last content was written on an earlier day in UTC, with an interval of one hour (`PT1H`) when it was written in an earlier hour.
- **The rotation is checked before a log-entry is written.** A log-file is therefore only rotated when a new log-entry arrives, and a log-entry is never written to the log-file of the previous day.
- **The retention-period starts with the last line of a rotated log-file,** because a rotated log-file keeps its last-write-time. So every line is available for at least the retention-period.
- **Only rotated log-files are removed,** and only the ones of the same log-file (`<name>.archive.*<extension>` in the same folder). The removal is done with the first log-entry after the start and then once per day (UTC).
- **Rotated log-files are not compressed.**
