using GRYLibrary.Core.ExecutePrograms.WaitingStates;
using System.Collections.Generic;
using System.Text;

namespace GRYLibrary.Core.ExecutePrograms
{
    public class ExternalProgramExecutorConfiguration
    {
        public string Program { get; set; }

        /// <summary>
        /// Environment-variables which are applied to the started child-process on top of the inherited environment: each
        /// entry defines a new environment-variable for the child-process or overrides an inherited one with the same
        /// name. Environment-variables which are not listed here stay inherited from the executor's process unchanged.
        /// An empty map (the default) leaves the child-process's environment exactly as inherited.
        /// </summary>
        public IDictionary<string, string> EnvironmentVariables { get; set; } = new Dictionary<string, string>();

        public string Argument { get; set; } = string.Empty;
        public bool ArgumentIsBase64Encoded { get; set; } = false;
        public string WorkingDirectory { get; set; } = null;
        /// <remarks>
        /// Default-value: <see cref="Verbosity.Quiet"/>
        /// </remarks>
        public Verbosity Verbosity
        {
            get;
            set;
        } = Verbosity.Quiet;
        public bool PrintErrorsAsInformation { get; set; } = false;
        public bool AddLogOverhead { get; set; } = false;
        public string LogFile { get; set; } = null;
        public string StdOutFile { get; set; } = null;
        public string StdErrFile { get; set; } = null;
        public string ExitCodeFile { get; set; } = null;
        public string ProcessIdFile { get; set; } = null;
        public int? TimeoutInMilliseconds { get; set; } = null;
        public string Title { get; set; } = null;
        public WaitingState WaitingState { get; set; } = new RunSynchronously();
        public bool CreateWindow { get; set; } = true;
        public string LogNamespace { get; set; } = null;
        public string User { get; set; } = null;
        public string Password { get; set; } = null;
        public bool UpdateConsoleTitle { get; set; } = false;
        public bool AdaptLogLevelDependentPrefix { get; set; } = true;
        public bool RedirectStandardInput { get; set; } = false;
        /// <remarks>
        /// If this property is set to false, then <see cref="ExternalProgramExecutor.AllStdOutLines"/> will remain empty and <see cref="ExternalProgramExecutor.LogObject"/> will not have any entry.
        /// </remarks>
        public bool RedirectStandardOutput
        {
            get;
            set;
        } = true;
        /// <remarks>
        /// If this property is set to false, then <see cref="ExternalProgramExecutor.AllStdErrLines"/> will remain empty and <see cref="ExternalProgramExecutor.LogObject"/> will not have any entry.
        /// </remarks>
        public bool RedirectStandardError
        {
            get;
            set;
        } = true;
        public Encoding EncodingOfStandardInputAndStandardOutput { get; set; } = new UTF8Encoding(false);
    }
}