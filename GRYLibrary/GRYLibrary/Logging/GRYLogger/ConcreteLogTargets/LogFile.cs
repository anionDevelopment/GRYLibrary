using GRYLibrary.Core.APIServer.Services.Interfaces;
using GRYLibrary.Core.Misc;
using GRYLibrary.Core.Misc.FilePath;
using System;
using System.Collections.Generic;
using System.Text;

namespace GRYLibrary.Core.Logging.GRYLogger.ConcreteLogTargets
{
    public sealed class LogFile : GRYLogTarget
    {
        public LogFile() { }
        public AbstractFilePath File { get; set; }
        public string Encoding { get; set; } = "utf-8";
        /// <summary>
        /// Represents the size which lets the logfile be rotated when it is exceeded.
        /// 0 means that the logfile is not rotated because of its size.
        /// </summary>
        public uint MaxLogFileSizeInBytes { get; set; } = 0;
        /// <summary>
        /// Represents the length of the periods of time which get their own logfile.
        /// The periods are aligned to UTC, so with an interval of one day the logfile is rotated when its last content was written on an earlier day in UTC and with an interval of one hour when it was written in an earlier hour.
        /// <see langword="null"/> means that the logfile is not rotated because of the time which has passed.
        /// </summary>
        public TimeSpan? RotationInterval { get; set; } = null;
        /// <summary>
        /// Represents the amount of days a rotated logfile is kept after its last content was written.
        /// 0 means that rotated logfiles are never removed.
        /// </summary>
        /// <remarks>
        /// Only rotated logfiles are removed. So this value has no effect as long as the logfile is not rotated (see <see cref="MaxLogFileSizeInBytes"/> and <see cref="RotationInterval"/>).
        /// </remarks>
        public uint RetentionOfRotatedLogFilesInDays { get; set; } = 0;
        private readonly IList<string> _Pool = [];
        public int PreFlushPoolSize { get; set; } = 1;
        private string _BasePath;
        private ITimeService _TimeService;
        private readonly LogFileRotator _LogFileRotator = new LogFileRotator();
        protected override void ExecuteImplementation(LogItem logItem, GRYLog logObject)
        {
            this._BasePath = logObject.BasePath;
            this._TimeService = logObject._TimeService;
            logItem.Format(logObject.Configuration, out string formattedMessage, out int _, out int _, out ConsoleColor _, this.Format);
            this._Pool.Add(formattedMessage);
            if (this.PreFlushPoolSize <= this._Pool.Count)
            {
                this.Flush();
            }
        }

        public void Flush()
        {
            if (string.IsNullOrWhiteSpace(this._BasePath))
            {
                throw new NullReferenceException($"{nameof(this._BasePath)} is not defined.");
            }
            string logfile = this.File.GetPath(this._BasePath);
            DateTimeOffset now = this._TimeService.GetCurrentTimeInUTCAsDateTimeOffset();
            this._LogFileRotator.RotateIfRequired(logfile, this.MaxLogFileSizeInBytes, this.RotationInterval, now);
            Utilities.EnsureFileExists(logfile, true);
            this._LogFileRotator.RemoveExpiredRotatedLogFilesIfRequired(logfile, this.RetentionOfRotatedLogFilesInDays, now);
            string result = string.Empty;
            for (int i = 0; i < this._Pool.Count; i++)
            {
                if (!(i == 0 && Utilities.FileIsEmpty(logfile)))
                {
                    result += Environment.NewLine;
                }
                result += this._Pool[i];
            }
            Encoding encoding = Utilities.GetEncodingByIdentifier(this.Encoding);
            System.IO.File.AppendAllText(logfile, result, encoding);
            this._Pool.Clear();
        }

        public override HashSet<Type> FurtherGetExtraTypesWhichAreRequiredForSerialization()
        {
            return [];
        }

        public override void Dispose()
        {
            this.Flush();
        }

        public override bool Equals(object obj)
        {
            return base.Equals(obj);
        }

        public override int GetHashCode()
        {
            return base.GetHashCode();
        }
    }
}