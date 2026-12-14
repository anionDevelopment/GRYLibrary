using GRYLibrary.Core.Logging.GRYLogger;
using GRYLibrary.Core.Logging.GRYLogger.ConcreteLogTargets;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace GRYLibrary.Tests.Testcases
{
    [TestClass]
    public class LogFileRotatorTests
    {
        private static readonly DateTimeOffset _Now = new DateTimeOffset(2026, 12, 14, 10, 30, 15, 123, TimeSpan.Zero);

        private static string CreateTestFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), $"GRYLibraryTests_{nameof(LogFileRotatorTests)}_{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static string CreateFile(string folder, string name, string content, DateTimeOffset lastWriteTime)
        {
            string file = Path.Combine(folder, name);
            File.WriteAllText(file, content);
            File.SetLastWriteTimeUtc(file, lastWriteTime.UtcDateTime);
            return file;
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void LogFileOfAnEarlierDayIsRotatedByRenamingIt()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "content of yesterday", _Now.AddDays(-1));

                // act
                new LogFileRotator().RotateIfRequired(logFile, 0, TimeSpan.FromDays(1), _Now);

                // assert
                string rotatedLogFile = Path.Combine(folder, "Server.archive.20261214T103015123Z.log");
                Assert.IsFalse(File.Exists(logFile));
                Assert.AreEqual("content of yesterday", File.ReadAllText(rotatedLogFile));
                Assert.AreEqual(_Now.AddDays(-1).UtcDateTime, File.GetLastWriteTimeUtc(rotatedLogFile));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void LogFileOfTheSameDayIsNotRotated()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "content of today", _Now.AddHours(-10));

                // act
                new LogFileRotator().RotateIfRequired(logFile, 0, TimeSpan.FromDays(1), _Now);

                // assert
                Assert.AreEqual("content of today", File.ReadAllText(logFile));
                Assert.HasCount(1, Directory.GetFiles(folder));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void RotationPeriodsAreAlignedToUTC()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFileOfTheSameHour = CreateFile(folder, "SameHour.log", "content", _Now.AddMinutes(-30));
                string logFileOfAnEarlierHour = CreateFile(folder, "EarlierHour.log", "content", _Now.AddMinutes(-31));
                LogFileRotator rotator = new LogFileRotator();

                // act
                rotator.RotateIfRequired(logFileOfTheSameHour, 0, TimeSpan.FromHours(1), _Now);
                rotator.RotateIfRequired(logFileOfAnEarlierHour, 0, TimeSpan.FromHours(1), _Now);

                // assert
                Assert.IsTrue(File.Exists(logFileOfTheSameHour));
                Assert.IsFalse(File.Exists(logFileOfAnEarlierHour));
                Assert.IsTrue(File.Exists(Path.Combine(folder, "EarlierHour.archive.20261214T103015123Z.log")));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void RotationSettingsOfTheLogFileTargetAreSerializedAsAttributes()
        {
            // arrange
            GRYLogConfiguration configuration = GRYLogConfiguration.GetCommonConfiguration("./Server.log", false);
            configuration.SetRotationOfLogFiles(TimeSpan.FromDays(1), 7);
            GRYLibrary.Core.XMLSerializer.SimpleGenericXMLSerializer<GRYLogConfiguration> serializer = new GRYLibrary.Core.XMLSerializer.SimpleGenericXMLSerializer<GRYLogConfiguration>();

            // act
            string serialized = serializer.Serialize(configuration);
            LogFile deserializedLogFileTarget = serializer.Deserialize(serialized).GetLogTarget<LogFile>();

            // assert
            Assert.Contains("RotationInterval=\"P1D\"", serialized);
            Assert.Contains("RetentionOfRotatedLogFilesInDays=\"7\"", serialized);
            Assert.AreEqual(TimeSpan.FromDays(1), deserializedLogFileTarget.RotationInterval);
            Assert.AreEqual(7u, deserializedLogFileTarget.RetentionOfRotatedLogFilesInDays);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void LogFileIsNotRotatedWhenRotationIsSwitchedOff()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "old and large content", _Now.AddDays(-400));

                // act
                new LogFileRotator().RotateIfRequired(logFile, 0, null, _Now);

                // assert
                Assert.AreEqual("old and large content", File.ReadAllText(logFile));
                Assert.HasCount(1, Directory.GetFiles(folder));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void LogFileWhichExceedsTheMaximalSizeIsRotated()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Requests.txt", "0123456789", _Now);

                // act
                new LogFileRotator().RotateIfRequired(logFile, 5, null, _Now);

                // assert
                Assert.IsFalse(File.Exists(logFile));
                Assert.AreEqual("0123456789", File.ReadAllText(Path.Combine(folder, "Requests.archive.20261214T103015123Z.txt")));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void EmptyOrMissingLogFileIsNotRotated()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string emptyLogFile = CreateFile(folder, "Empty.log", string.Empty, _Now.AddDays(-3));
                string missingLogFile = Path.Combine(folder, "Missing.log");
                LogFileRotator rotator = new LogFileRotator();

                // act
                rotator.RotateIfRequired(emptyLogFile, 5, TimeSpan.FromDays(1), _Now);
                rotator.RotateIfRequired(missingLogFile, 5, TimeSpan.FromDays(1), _Now);

                // assert
                Assert.IsTrue(File.Exists(emptyLogFile));
                Assert.HasCount(1, Directory.GetFiles(folder));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void RotationIsPostponedWhenTheRotatedLogFileAlreadyExists()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "new content", _Now.AddDays(-1));
                string existingRotatedLogFile = CreateFile(folder, "Server.archive.20261214T103015123Z.log", "already rotated content", _Now.AddDays(-1));

                // act
                new LogFileRotator().RotateIfRequired(logFile, 0, TimeSpan.FromDays(1), _Now);

                // assert
                Assert.AreEqual("new content", File.ReadAllText(logFile));
                Assert.AreEqual("already rotated content", File.ReadAllText(existingRotatedLogFile));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void OnlyExpiredRotatedLogFilesOfTheLogFileAreRemoved()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "current content", _Now.AddDays(-30));
                string expiredRotatedLogFile = CreateFile(folder, "Server.archive.20261206T000000000Z.log", "expired", _Now.AddDays(-8));
                string expiredRotatedLogFileWithCounter = CreateFile(folder, "Server.archive.000001.log", "expired", _Now.AddDays(-100));
                string keptRotatedLogFile = CreateFile(folder, "Server.archive.20261208T000000000Z.log", "kept", _Now.AddDays(-6));
                string rotatedLogFileOfAnotherLogFile = CreateFile(folder, "Requests.archive.20261206T000000000Z.log", "other logfile", _Now.AddDays(-8));
                string otherFile = CreateFile(folder, "Server.archive.txt", "other file", _Now.AddDays(-8));

                // act
                new LogFileRotator().RemoveExpiredRotatedLogFilesIfRequired(logFile, 7, _Now);

                // assert
                Assert.IsFalse(File.Exists(expiredRotatedLogFile));
                Assert.IsFalse(File.Exists(expiredRotatedLogFileWithCounter));
                Assert.IsTrue(File.Exists(keptRotatedLogFile));
                Assert.IsTrue(File.Exists(rotatedLogFileOfAnotherLogFile));
                Assert.IsTrue(File.Exists(otherFile));
                Assert.IsTrue(File.Exists(logFile));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void NoRotatedLogFileIsRemovedWithoutRetentionPeriod()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "current content", _Now);
                string oldRotatedLogFile = CreateFile(folder, "Server.archive.20200101T000000000Z.log", "old", _Now.AddDays(-2000));

                // act
                new LogFileRotator().RemoveExpiredRotatedLogFilesIfRequired(logFile, 0, _Now);

                // assert
                Assert.IsTrue(File.Exists(oldRotatedLogFile));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void ExpiredRotatedLogFilesAreRemovedAtMostOncePerDay()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "current content", _Now);
                LogFileRotator rotator = new LogFileRotator();
                rotator.RemoveExpiredRotatedLogFilesIfRequired(logFile, 7, _Now);
                string expiredRotatedLogFile = CreateFile(folder, "Server.archive.20261201T000000000Z.log", "expired", _Now.AddDays(-13));

                // act and assert
                rotator.RemoveExpiredRotatedLogFilesIfRequired(logFile, 7, _Now.AddHours(1));
                Assert.IsTrue(File.Exists(expiredRotatedLogFile));
                rotator.RemoveExpiredRotatedLogFilesIfRequired(logFile, 7, _Now.AddDays(1));
                Assert.IsFalse(File.Exists(expiredRotatedLogFile));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void LogFileTargetRotatesTheLogFileOfAnEarlierDayBeforeItWritesTheLogEntry()
        {
            string folder = CreateTestFolder();
            try
            {
                // arrange
                string logFile = CreateFile(folder, "Server.log", "content of an earlier day", DateTimeOffset.UtcNow.AddDays(-2));
                string expiredRotatedLogFile = CreateFile(folder, "Server.archive.20200101T000000000Z.log", "expired", DateTimeOffset.UtcNow.AddDays(-30));
                GRYLogConfiguration configuration = GRYLogConfiguration.GetCommonConfiguration(logFile, false);
                LogFile logFileTarget = configuration.GetLogTarget<LogFile>();
                logFileTarget.Format = GRYLogLogFormat.OnlyMessage;
                configuration.LogTargets = [logFileTarget];
                configuration.SetRotationOfLogFiles(TimeSpan.FromDays(1), 7);
                GRYLog logObject = GRYLog.Create(configuration, nameof(LogFileRotatorTests));
                logObject.BasePath = folder;

                // act
                logObject.Log("new log-entry", Microsoft.Extensions.Logging.LogLevel.Information);

                // assert
                Assert.AreEqual("new log-entry", File.ReadAllText(logFile));
                string[] rotatedLogFiles = Directory.GetFiles(folder, LogFileRotator.GetSearchPatternForRotatedLogFiles(logFile));
                Assert.HasCount(1, rotatedLogFiles);
                Assert.AreEqual("content of an earlier day", File.ReadAllText(rotatedLogFiles[0]));
                Assert.IsFalse(File.Exists(expiredRotatedLogFile));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
