using System;
using System.Globalization;
using System.IO;

namespace GRYLibrary.Core.Logging.GRYLogger.ConcreteLogTargets
{
    /// <summary>
    /// Rotates a logfile and removes the rotated logfiles whose retention-period is over.
    /// </summary>
    /// <remarks>
    /// A logfile is rotated by renaming it, so a log-shipper which follows the file by its identity (and not by its name) reads it completely.
    /// The rotated logfile keeps its last-write-time, so the retention-period of a rotated logfile starts with the last line which was written to it.
    /// </remarks>
    internal sealed class LogFileRotator
    {
        internal const string RotatedLogFileMarker = ".archive.";
        internal const string RotatedLogFileTimestampFormat = "yyyyMMdd'T'HHmmssfff'Z'";
        private DateTime? _DayOfLastRemovalOfExpiredRotatedLogFiles = null;

        /// <summary>
        /// Rotates <paramref name="logFile"/> if its size requires it or if its last content was written in an earlier rotation-period.
        /// </summary>
        /// <remarks>
        /// This function must be called before new content is written to <paramref name="logFile"/>.
        /// It does not create a new empty logfile.
        /// </remarks>
        internal void RotateIfRequired(string logFile, uint maxLogFileSizeInBytes, TimeSpan? rotationInterval, DateTimeOffset now)
        {
            if (!this.RotationIsRequired(logFile, maxLogFileSizeInBytes, rotationInterval, now))
            {
                return;
            }
            string rotatedLogFile = GetRotatedLogFile(logFile, now);
            if (File.Exists(rotatedLogFile))
            {
                //There was already a rotation in this millisecond. The logfile will be rotated when the next content is written.
                return;
            }
            File.Move(logFile, rotatedLogFile);
        }

        /// <summary>
        /// Removes the rotated logfiles of <paramref name="logFile"/> whose last content was written more than <paramref name="retentionOfRotatedLogFilesInDays"/> days ago.
        /// </summary>
        /// <remarks>
        /// The removal is done at most once per day (in UTC) because it has to enumerate the files of the folder.
        /// </remarks>
        internal void RemoveExpiredRotatedLogFilesIfRequired(string logFile, uint retentionOfRotatedLogFilesInDays, DateTimeOffset now)
        {
            if (retentionOfRotatedLogFilesInDays == 0)
            {
                return;
            }
            DateTime today = now.UtcDateTime.Date;
            if (this._DayOfLastRemovalOfExpiredRotatedLogFiles == today)
            {
                return;
            }
            DateTime oldestAllowedLastWriteTime = now.UtcDateTime.AddDays(-retentionOfRotatedLogFilesInDays);
            foreach (string rotatedLogFile in Directory.EnumerateFiles(GetFolder(logFile), GetSearchPatternForRotatedLogFiles(logFile), SearchOption.TopDirectoryOnly))
            {
                if (File.GetLastWriteTimeUtc(rotatedLogFile) < oldestAllowedLastWriteTime)
                {
                    File.Delete(rotatedLogFile);
                }
            }
            this._DayOfLastRemovalOfExpiredRotatedLogFiles = today;
        }

        internal static string GetRotatedLogFile(string logFile, DateTimeOffset momentOfRotation)
        {
            string timestamp = momentOfRotation.UtcDateTime.ToString(RotatedLogFileTimestampFormat, CultureInfo.InvariantCulture);
            return Path.Combine(GetFolder(logFile), $"{Path.GetFileNameWithoutExtension(logFile)}{RotatedLogFileMarker}{timestamp}{Path.GetExtension(logFile)}");
        }

        private static string GetFolder(string logFile)
        {
            string? folder = Path.GetDirectoryName(logFile);
            if (string.IsNullOrEmpty(folder))
            {
                throw new ArgumentException($"The folder of the logfile '{logFile}' can not be determined.", nameof(logFile));
            }
            return folder;
        }

        internal static string GetSearchPatternForRotatedLogFiles(string logFile)
        {
            return $"{Path.GetFileNameWithoutExtension(logFile)}{RotatedLogFileMarker}*{Path.GetExtension(logFile)}";
        }

        private bool RotationIsRequired(string logFile, uint maxLogFileSizeInBytes, TimeSpan? rotationInterval, DateTimeOffset now)
        {
            FileInfo fileInfo = new FileInfo(logFile);
            if (!fileInfo.Exists || fileInfo.Length == 0)
            {
                return false;
            }
            if (maxLogFileSizeInBytes != 0 && maxLogFileSizeInBytes < fileInfo.Length)
            {
                return true;
            }
            if (rotationInterval == null)
            {
                return false;
            }
            if (rotationInterval.Value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(rotationInterval), rotationInterval, "The rotation-interval must be positive.");
            }
            return GetIndexOfRotationPeriod(fileInfo.LastWriteTimeUtc, rotationInterval.Value) < GetIndexOfRotationPeriod(now.UtcDateTime, rotationInterval.Value);
        }

        /// <summary>
        /// Returns the index of the period of time with the length <paramref name="rotationInterval"/> which contains <paramref name="momentInUTC"/>.
        /// The periods are aligned to UTC, so with an interval of one day a new period begins at every midnight in UTC.
        /// </summary>
        private static long GetIndexOfRotationPeriod(DateTime momentInUTC, TimeSpan rotationInterval)
        {
            return momentInUTC.Ticks / rotationInterval.Ticks;
        }
    }
}
