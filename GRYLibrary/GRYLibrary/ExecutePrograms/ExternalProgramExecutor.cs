using GRYLibrary.Core.Exceptions;
using GRYLibrary.Core.ExecutePrograms.Detached;
using GRYLibrary.Core.ExecutePrograms.WaitingStates;
using GRYLibrary.Core.Logging.GRYLogger;
using GRYLibrary.Core.Misc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace GRYLibrary.Core.ExecutePrograms
{
    public sealed class ExternalProgramExecutor : IDisposable
    {
        private readonly object _ExecutionLockObject = new();
        public ExternalProgramExecutor(string programPathAndFile) : this(programPathAndFile, Utilities.EmptyString, null)
        {
        }
        public ExternalProgramExecutor(string programPathAndFile, string arguments) : this(programPathAndFile, arguments, null)
        {
        }
        public ExternalProgramExecutor(string program, string argument, string workingDirectory) : this(new ExternalProgramExecutorConfiguration()
        {
            Program = program,
            Argument = argument,
            WorkingDirectory = workingDirectory
        })
        {
        }
        public ExternalProgramExecutor(ExternalProgramExecutorConfiguration configuration)
        {
            this.Configuration = configuration;
        }
        public ExternalProgramExecutorConfiguration Configuration
        {
            get;
            private set;
        }
        public ExecutionState CurrentExecutionState { get; private set; } = ExecutionState.NotStarted;
        public IGRYLog LogObject { get; set; }
        internal string CMD { get; private set; }
        public delegate void ExecutionFinishedHandler(ExternalProgramExecutor sender, int exitCode);
        public event ExecutionFinishedHandler ExecutionFinishedEvent;
        public delegate void OutputLineReceivedHandler(ExternalProgramExecutor sender, string line);
        /// <summary>
        /// Will be raised for each line the executed program writes to its standard-output-stream, at the moment the
        /// line is received while the program is still running. The line is passed in the same normalized form in
        /// which it is also added to <see cref="AllStdOutLines"/> (trimmed; empty lines are skipped). This allows a
        /// caller to process the output incrementally instead of only after the execution has finished. The event is
        /// only raised when <see cref="ExternalProgramExecutorConfiguration.RedirectStandardOutput"/> is enabled and it
        /// is not raised for a detached execution.
        /// </summary>
        /// <remarks>
        /// The event is raised on an internal thread. A handler for the standard-output-stream and a handler for the
        /// standard-error-stream can therefore run concurrently to each other, so a handler must not assume to be
        /// called on the caller's thread.
        /// </remarks>
        public event OutputLineReceivedHandler StandardOutputLineReceivedEvent;
        /// <summary>
        /// Will be raised for each line the executed program writes to its standard-error-stream, analogous to
        /// <see cref="StandardOutputLineReceivedEvent"/>. The line is passed in the same normalized form in which it is
        /// also added to <see cref="AllStdErrLines"/>. The event is only raised when
        /// <see cref="ExternalProgramExecutorConfiguration.RedirectStandardError"/> is enabled and it is not raised for
        /// a detached execution.
        /// </summary>
        public event OutputLineReceivedHandler StandardErrorLineReceivedEvent;
        private bool _Running = false;
        private bool _IsDetached = false;
        private TimeSpan _ExecutionDuration = default;
        public TimeSpan ExecutionDuration
        {
            get
            {
                if (this._IsDetached)
                {
                    throw new InvalidOperationException(GetDetachedNotAvailableMessage(nameof(this.ExecutionDuration)));
                }
                if (this.CurrentExecutionState == ExecutionState.Terminated)
                {
                    return this._ExecutionDuration;
                }
                else
                {
                    throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.ExecutionDuration), ExecutionState.Terminated, true));
                }
            }
            private set => this._ExecutionDuration = value;
        }
        public bool IsRunning => this._Running;
        private readonly object _LockObject = new();
        private readonly ConcurrentQueue<(LogLevel, string)> _NotLoggedOutputLines = new();
        public void Run()
        {
            this.Configuration.WaitingState.Accept(new WaitingStateRunVisitor(this));
        }

        private class WaitingStateRunVisitor : IWaitingStateVisitor
        {
            private readonly ExternalProgramExecutor _ExternalProgramExecutor;

            public WaitingStateRunVisitor(ExternalProgramExecutor externalProgramExecutor)
            {
                this._ExternalProgramExecutor = externalProgramExecutor;
            }

            public void Handle(RunAsynchronously runAsynchronously)
            {
                if (runAsynchronously.RunDetached)
                {
                    this._ExternalProgramExecutor.StartDetached();
                }
                else
                {
                    this._ExternalProgramExecutor.StartAsynchronously();
                }
            }

            public void Handle(RunSynchronously runSynchronously)
            {
                this._ExternalProgramExecutor.StartSynchronously();
            }
        }
        private Task StartAsynchronously()
        {
            this.Prepare();
            return this.StartProgram();
        }
        /// <summary>
        /// Starts the program detached (fire-and-forget): the operating-system does not treat it as a child-process of
        /// this executor and it keeps running after this executor is disposed. No standard-streams are redirected, no
        /// exit-code is captured, no timeout is enforced and the process is not terminated on dispose. Only the
        /// <see cref="ProcessId"/> becomes available.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// Will be thrown if the given working-directory does not exist, or if a detached execution is combined with
        /// running the program as another user.
        /// </exception>
        /// <exception cref="ProcessStartException">
        /// Will be thrown if the process could not be started.
        /// </exception>
        private void StartDetached()
        {
            this._IsDetached = true;
            this.Prepare();
            if (this.Configuration.User != null)
            {
                throw new ArgumentException("A detached execution can not be combined with running the program as another user.");
            }
            if (!Directory.Exists(this.Configuration.WorkingDirectory))
            {
                throw new ArgumentException($"The specified working-directory '{this.Configuration.WorkingDirectory}' does not exist.");
            }
            this._SubNamespace = this.LogObject.UseSubNamespace(this.Configuration.LogNamespace);
            try
            {
                IDetachedProcessStarter starter = DetachedProcessStarter.GetForCurrentPlatform();
                IReadOnlyDictionary<string, string> additionalEnvironmentVariables = new Dictionary<string, string>(this.Configuration.EnvironmentVariables);
                this.ProcessId = starter.StartDetached(this.Configuration.Program, this.Configuration.Argument, this.Configuration.WorkingDirectory, this.Configuration.CreateWindow, additionalEnvironmentVariables);
                this._Running = false;
                if (this.Configuration.Verbosity != Verbosity.Quiet)
                {
                    this.LogObject.Log($"Started detached program with process-id {this.ProcessId}.", LogLevel.Debug);
                }
                this.CurrentExecutionState = ExecutionState.Terminated;
            }
            catch (Exception exception)
            {
                Utilities.IgnoreExceptions(() => this._SubNamespace?.Dispose());
                Exception processStartException = new ProcessStartException($"Exception occurred while starting detached execution '{this.Configuration.Title}'", exception);
                this.LogException(processStartException);
                throw processStartException;
            }
            Utilities.IgnoreExceptions(() => this._SubNamespace?.Dispose());
        }
        /// <summary>
        /// Starts the program which was set in the properties.
        /// </summary>
        /// <returns>
        /// The exit-code of the executed program will be returned.
        /// </returns>
        /// <exception cref="UnexpectedExitCodeException">
        /// Will be thrown if <see cref="RunSynchronously.ThrowErrorIfExitCodeIsNotZero"/> and the exitcode of the executed program is not 0.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Will be thrown if <see cref="StartSynchronously"/> was already called.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Will be thrown if the given working-directory does not exist.
        /// </exception>
        /// <exception cref="ProcessStartException">
        /// Will be thrown if the process could not be started.
        /// </exception>
        private int StartSynchronously()
        {
            Task task = this.StartAsynchronously();
            task.Wait();
            return this.ExitCode;
        }
        private void Prepare()
        {
            this.CheckIfStartOperationWasAlreadyCalled();
            if (string.IsNullOrWhiteSpace(this.Configuration.LogNamespace))
            {
                this.Configuration.LogNamespace = string.Empty;
            }
            if (this.LogObject == default)
            {
                GRYLog grylog = GRYLog.Create();
                this.LogObject = grylog;
                if (this.Configuration.Verbosity == Verbosity.Verbose)
                {
                    foreach (GRYLogTarget logtarget in this.LogObject.Configuration.LogTargets)
                    {
                        logtarget.LogLevels.Add(LogLevel.Debug);
                    }
                }
            }
            this.ResolvePaths();
            this.CMD = $"{this.Configuration.WorkingDirectory}>{this.Configuration.Program} {this.Configuration.Argument}";
            if (this.Configuration.Title == null)
            {
                this.Configuration.Title = string.Empty;
            }
            this.LogStart();
        }

        public static string CreateEpewArgumentString(string programPathAndFile, string arguments, string workingDirectory, bool printErrorsAsInformation, int? timeoutInMilliseconds, Verbosity verbosity, bool addLogOverhead, string logFile, string title, WaitingState waitingState, string logNamespace, string user, string password)
        {
            string result = $"--Program \"{programPathAndFile}\"";
            if (arguments != null)
            {
                result = $"{result} --Argument {Convert.ToBase64String(new System.Text.UTF8Encoding(false).GetBytes(arguments))} ";
                result = $"{result} --ArgumentIsBase64Encoded";
            }
            if (workingDirectory != null)
            {
                result = $"{result} --Workingdirectory \"{workingDirectory}\"";
            }
            if (timeoutInMilliseconds.HasValue)
            {
                result = $"{result} --TimeoutInMilliseconds \"{timeoutInMilliseconds}\"";
            }
            result = $"{result} --Verbosity {(int)verbosity}";
            if (printErrorsAsInformation)
            {
                result = $"{result} --PrintErrorsAsInformation";
            }
            if (addLogOverhead)
            {
                result = $"{result} --AddLogOverhead";
            }
            if (logFile != null)
            {
                result = $"{result} --LogFile \"{logFile}\"";
            }
            if (title != null)
            {
                result = $"{result} --Title \"{title}\"";
            }
            //TODO handle waiting-state
            if (logNamespace != null)
            {
                result = $"{result} --LogNamespace \"{logNamespace}\"";
            }
            if (user != null)
            {
                result = $"{result} --User \"{user}\" --Password \"{password}\"";
            }
            string waitingStateArgument = waitingState.Accept(_GetWaitingStateCreateEpewArgumentStringVisitor);
            if (waitingStateArgument.Length > 0)
            {
                result = $"{result} {waitingStateArgument}";
            }
            // TODO add missing Epew-arguments
            return result;
        }
        private static readonly IWaitingStateVisitor<string> _GetWaitingStateCreateEpewArgumentStringVisitor = new GetWaitingStateCreateEpewArgumentStringVisitor();
        private class GetWaitingStateCreateEpewArgumentStringVisitor : IWaitingStateVisitor<string>
        {
            public string Handle(RunAsynchronously runAsynchronously)
            {
                // Epew's --NotSynchronous option carries the RunDetached-value (True/False).
                return $"--NotSynchronous {runAsynchronously.RunDetached}";
            }

            public string Handle(RunSynchronously runSynchronously)
            {
                // Epew has no argument for ThrowErrorIfExitCodeIsNotZero: Epew returns the exit-code of the executed program, so the caller of Epew decides how to handle a non-zero exit-code.
                return string.Empty;
            }
        }

        /// <returns>
        /// Returns a summary of the executed program with its error-code, console-outputs, etc.
        /// </returns>
        /// <remarks>
        /// This summary is designed for readability and not for a further program-controlled processing of the data. For that purpose please read out the properties of this object.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// If the process is not terminated yet.
        /// </exception>
        public string GetSummaryOfExecutedProgram(bool includeStdOutAndStdErr = false)
        {
            if (this.CurrentExecutionState == ExecutionState.Terminated)
            {
                string result = $"{nameof(ExternalProgramExecutor)}-summary:";
                result = result + Environment.NewLine + $"Title: {this.Configuration.Title}";
                result = result + Environment.NewLine + $"Executed program: {this.CMD}";
                result = result + Environment.NewLine + $"Process-Id: {this.ProcessId}";
                result = result + Environment.NewLine + $"Exit-code: {this.ExitCode}";
                result = result + Environment.NewLine + $"Execution-duration: {this.ExecutionDuration:d'd 'h'h 'm'm 's's'}";
                if (includeStdOutAndStdErr)
                {
                    result = result + Environment.NewLine + $"StdOut:" + Environment.NewLine + string.Join(Environment.NewLine + "    ", this.AllStdOutLines);
                    result = result + Environment.NewLine + $"StdErr:" + Environment.NewLine + string.Join(Environment.NewLine + "    ", this.AllStdErrLines);
                }
                return result;
            }
            else
            {
                throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.GetSummaryOfExecutedProgram), ExecutionState.Terminated, true));
            }
        }

        private void LogStart()
        {
            if (this.Configuration.Verbosity != Verbosity.Quiet)
            {
                if (string.IsNullOrWhiteSpace(this.Configuration.Title))
                {
                    this.LogObject.Log($"Start executing program", LogLevel.Debug);
                }
                else
                {
                    this.LogObject.Log($"Start executing '{this.Configuration.Title}'", LogLevel.Debug);
                }
                this.LogObject.Log($"Program which will be executed: {this.CMD}", LogLevel.Debug);
            }
        }
        private void LogImmediatelyAfterStart(int processId)
        {
            this.LogObject.Log($"Process-Id of started program: " + processId, LogLevel.Debug);
            if (this.Configuration.Verbosity is Verbosity.Full or Verbosity.Verbose)
            {
                this.LogObject.Log("Output-lines:", LogLevel.Debug);
            }
        }

        private void LogException(Exception exception)
        {
            this.LogObject.Log(exception);
        }

        private void LogEnd()
        {
            this.LogObject.Log($"Finished executing program.", LogLevel.Debug);
            foreach (string line in Utilities.SplitOnNewLineCharacter(this.GetSummaryOfExecutedProgram()))
            {
                this.LogObject.Log(line, LogLevel.Debug);
            }
        }

        public Process _Process = new Process();
        private IDisposable _SubNamespace;
        private readonly Stopwatch _StopWatch = new();
        /// <summary>
        /// Ensures that <see cref="_Process"/> can not be terminated and disposed at the same time.
        /// </summary>
        private readonly object _ProcessLockObject = new();
        private bool _ProcessIsDisposed = false;
        private Task StartProgram()
        {
            this._SubNamespace = this.LogObject.UseSubNamespace(this.Configuration.LogNamespace);
            try
            {
                this.ProcessWasAbortedDueToTimeout = false;
                if (!Directory.Exists(this.Configuration.WorkingDirectory))
                {
                    throw new ArgumentException($"The specified working-directory '{this.Configuration.WorkingDirectory}' does not exist.");
                }
                ProcessStartInfo StartInfo = new(this.Configuration.Program)
                {
                    UseShellExecute = false,
                    ErrorDialog = false,
                    Arguments = this.Configuration.Argument,
                    WorkingDirectory = this.Configuration.WorkingDirectory,
                    RedirectStandardInput = this.Configuration.RedirectStandardInput,
                    StandardInputEncoding = this.Configuration.RedirectStandardInput ? this.Configuration.EncodingOfStandardInputAndStandardOutput : default,
                    RedirectStandardOutput = this.Configuration.RedirectStandardOutput,
                    StandardOutputEncoding = this.Configuration.RedirectStandardOutput ? this.Configuration.EncodingOfStandardInputAndStandardOutput : default,
                    RedirectStandardError = this.Configuration.RedirectStandardError,
                    StandardErrorEncoding = this.Configuration.RedirectStandardError ? this.Configuration.EncodingOfStandardInputAndStandardOutput : default,
                    CreateNoWindow = !this.Configuration.CreateWindow,
                };
                foreach (KeyValuePair<string, string> environmentVariable in this.Configuration.EnvironmentVariables)
                {
                    StartInfo.Environment[environmentVariable.Key] = environmentVariable.Value;
                }

                if (this.Configuration.User != null)
                {
                    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    {
                        System.Security.SecureString password = new System.Security.SecureString();
                        StartInfo.UserName = this.Configuration.User;
                        for (int x = 0; x < this.Configuration.Password.Length; x++)
                        {
                            password.AppendChar(this.Configuration.Password[x]);
                        }
                        StartInfo.Password = password;
                    }
                    else
                    {
                        throw new ArgumentException("Running as another user is currently only supported on Windows.");
                    }
                }
                this._Process.StartInfo = StartInfo;
                this._Process.OutputDataReceived += (sender, dataReceivedEventArgs) =>
                {
                    this.EnqueueInformation(dataReceivedEventArgs.Data);
                };
                this._Process.ErrorDataReceived += (sender, dataReceivedEventArgs) =>
                {
                    if (this.Configuration.PrintErrorsAsInformation)
                    {
                        this.EnqueueInformation(dataReceivedEventArgs.Data);
                    }
                    else
                    {
                        this.EnqueueError(dataReceivedEventArgs.Data);
                    }
                };
                this._StopWatch.Start();
                this._Process.Start();
                if (this.Configuration.RedirectStandardOutput)
                {
                    this._Process.BeginOutputReadLine();
                }
                if (this.Configuration.RedirectStandardError)
                {
                    this._Process.BeginErrorReadLine();
                }
                this.ProcessId = this._Process.Id;
                this._Running = true;
                this.LogImmediatelyAfterStart(this._ProcessId);
                Thread readLogItemsThread = new Thread(this.LogOutputImplementation)
                {
                    Name = $"Logger-Thread for '{this.Configuration.Title}' ({nameof(ExternalProgramExecutor)}({this.Configuration.Title}))",
                    IsBackground = true
                };
                readLogItemsThread.Start();
            }
            catch (Exception exception)
            {
                this.DisposeProcess();
                Exception processStartException = new ProcessStartException($"Exception occurred while start execution '{this.Configuration.Title}'", exception);
                this.LogException(processStartException);
                throw processStartException;
            }
            // The handler blocks until the executed program is ended, also when the program is executed
            // asynchronously. It therefore gets a thread of its own instead of a thread of the thread-pool.
            Task task = new(() => this.Configuration.WaitingState.Accept(new RunningHandler(this)), TaskCreationOptions.LongRunning);
            task.Start();
            return task;
        }
        private class RunningHandler : IWaitingStateVisitor
        {
            private readonly ExternalProgramExecutor _ExternalProgramExecutor;

            public RunningHandler(ExternalProgramExecutor externalProgramExecutor)
            {
                this._ExternalProgramExecutor = externalProgramExecutor;
            }

            /// <remarks>
            /// The execution of an asynchronously executed program has to be completed as well, because otherwise the
            /// result of the program would never become available, <see cref="IsRunning"/> would stay true for ever
            /// and the thread which logs the output of the program would never end. No caller waits for the task
            /// which executes this, so an exception must not leave this method.
            /// </remarks>
            public void Handle(RunAsynchronously runAsynchronously)
            {
                try
                {
                    this._ExternalProgramExecutor.CompleteExecution();
                }
                catch (Exception exception)
                {
                    if (this._ExternalProgramExecutor.Configuration.Verbosity != Verbosity.Quiet)
                    {
                        this._ExternalProgramExecutor.LogObject.Log("Error while finishing program-execution", exception);
                    }
                }
                finally
                {
                    this._ExternalProgramExecutor.DisposeProcess();
                }
            }

            public void Handle(RunSynchronously runSynchronously)
            {
                try
                {
                    this._ExternalProgramExecutor.CompleteExecution();
                    if (runSynchronously.ThrowErrorIfExitCodeIsNotZero && this._ExternalProgramExecutor.ExitCode != 0)
                    {
                        throw new UnexpectedExitCodeException(this._ExternalProgramExecutor);
                    }
                }
                catch (Exception exception)
                {
                    if (this._ExternalProgramExecutor.Configuration.Verbosity != Verbosity.Quiet)
                    {
                        this._ExternalProgramExecutor.LogObject.Log("Error while finishing program-execution", exception);
                    }
                    throw;
                }
                finally
                {
                    this._ExternalProgramExecutor.DisposeProcess();
                }
            }
        }

        /// <summary>
        /// Waits until the executed program is ended, takes over its result and makes its output available.
        /// </summary>
        private void CompleteExecution()
        {
            this.WaitForProcessEnd(this._Process, this._StopWatch);
            this.ExecutionDuration = this._StopWatch.Elapsed;
            this.ExitCode = this._Process.ExitCode;
            while (!this._NotLoggedOutputLines.IsEmpty)
            {
                Thread.Sleep(60);
            }
            lock (this._ExecutionLockObject)
            {
                this._AllStdOutLinesAsArray = [.. this._AllStdOutLines];
                this._AllStdErrLinesAsArray = [.. this._AllStdErrLines];
            }
            this.LogEnd();
            try
            {
                this.ExecutionFinishedEvent?.Invoke(this, this.ExitCode);
            }
            catch
            {
                Utilities.NoOperation();
            }
        }

        public void DisposeProcess()
        {
            lock (this._ProcessLockObject)
            {
                if (this._ProcessIsDisposed)
                {
                    return;
                }
                Utilities.IgnoreExceptions(() => this._SubNamespace?.Dispose());
                Utilities.IgnoreExceptions(() => this._Process?.Dispose());
                this._ProcessIsDisposed = true;
            }
        }

        private void WaitForProcessEnd(Process process, Stopwatch stopwatch)
        {
            if (this.Configuration.TimeoutInMilliseconds.HasValue)
            {
                if (process.WaitForExit(this.Configuration.TimeoutInMilliseconds.Value))
                {
                    // Must call WaitForExit() without timeout after the timed overload to ensure async
                    // OutputDataReceived/ErrorDataReceived callbacks finish before we continue.
                    // Without this, IOCP thread-pool threads can still be in-flight when the CLR
                    // profiler (coverlet) tries to freeze all threads for coverage collection → deadlock.
                    // See: https://learn.microsoft.com/dotnet/api/system.diagnostics.process.waitforexit
                    process.WaitForExit();
                    stopwatch.Stop();
                }
                else
                {
                    process.Kill(true);
                    process.WaitForExit();
                    stopwatch.Stop();
                    if (this.Configuration.Verbosity != Verbosity.Quiet)
                    {
                        this.LogObject.Log($"Execution was aborted due to a timeout. (The timeout was set to {Utilities.DurationToUserFriendlyString(TimeSpan.FromMilliseconds(this.Configuration.TimeoutInMilliseconds.Value))}).", LogLevel.Debug);
                    }
                    this.ProcessWasAbortedDueToTimeout = true;
                }
            }
            else
            {
                process.WaitForExit();
                stopwatch.Stop();
            }
            if (process.ExitCode != 0 && this.Configuration.Verbosity == Verbosity.Normal)
            {
                foreach (string stdOutLine in this._AllStdOutLines)
                {
                    this._NotLoggedOutputLines.Enqueue((LogLevel.Information, stdOutLine));
                }
                foreach (string stdErrLine in this._AllStdErrLines)
                {
                    this._NotLoggedOutputLines.Enqueue((LogLevel.Error, stdErrLine));
                }
            }
            this._Running = false;
            GRYLibrary.Core.Misc.Utilities.WaitUntilConditionIsTrue(() => this._NotLoggedOutputLines.IsEmpty, "Process-log-entries");
            this.CurrentExecutionState = ExecutionState.Terminated;
        }
        public void WaitUntilTerminated()
        {
            Utilities.WaitUntilConditionIsTrue(() =>
            {
                if (this.CurrentExecutionState != ExecutionState.Terminated)
                {
                    return false;
                }
                return true;
            }, "Wait-until-terminated");
        }
        private void CheckIfStartOperationWasAlreadyCalled()
        {
            lock (this._LockObject)
            {
                if (this.CurrentExecutionState != ExecutionState.NotStarted)
                {
                    throw new InvalidOperationException("The process was already started.");
                }
                this.CurrentExecutionState = ExecutionState.Running;
            }
        }

        private void ResolvePaths()
        {
            Tuple<string, string, string> temp = Utilities.ResolvePathOfProgram(this.Configuration.Program, this.Configuration.Argument, this.Configuration.WorkingDirectory);
            this.Configuration.Program = temp.Item1;
            this.Configuration.Argument = temp.Item2;
            this.Configuration.WorkingDirectory = temp.Item3;
            if (this.Configuration.Verbosity != Verbosity.Quiet)
            {
                this.LogObject.Log($"Program to execute with full path: {this.Configuration.Program}", LogLevel.Debug);
                this.LogObject.Log($"Program will be executed " + this.Configuration.WaitingState.Accept(GetWaitingStateLabelVisitor.GetWaitingStateLabelVisitorInstance), LogLevel.Debug);
            }
            if (string.IsNullOrWhiteSpace(this.Configuration.WorkingDirectory))
            {
                this.Configuration.WorkingDirectory = Directory.GetCurrentDirectory();
            }
            else
            {
                this.Configuration.WorkingDirectory = Utilities.ResolveToFullPath(this.Configuration.WorkingDirectory);
            }
        }
        private readonly IList<string> _AllStdErrLines = [];
        private string[] _AllStdErrLinesAsArray = [];
        /// <exception cref="InvalidOperationException">
        /// If the process is not terminated yet.
        /// </exception>
        public string[] AllStdErrLines
        {
            get
            {
                if (this._IsDetached)
                {
                    throw new InvalidOperationException(GetDetachedNotAvailableMessage(nameof(this.AllStdErrLines)));
                }
                if (this.CurrentExecutionState == ExecutionState.Terminated)
                {
                    return this._AllStdErrLinesAsArray;
                }
                else
                {
                    throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.AllStdErrLines), ExecutionState.Terminated, true));
                }
            }
        }
        public string[] AllStdErrLinesPartially
        {
            get
            {
                lock (this._ExecutionLockObject)
                {
                    return [.. this._AllStdErrLines];

                }
            }
        }

        private string GetInvalidOperationDueToNotTerminatedMessageByMembername(string name, ExecutionState state, bool requiredIn)
        {
            string requiredInAsString = requiredIn ? string.Empty : " not";
            return $"'{name}' is not available because the current {nameof(ExecutionState)}-value state is {Enum.GetName(this.CurrentExecutionState)} but it must{requiredInAsString} be in the state {Enum.GetName(state)} to be able to query it.";
        }

        private static string GetDetachedNotAvailableMessage(string name)
        {
            return $"'{name}' is not available for a detached execution because the executor does not supervise a detached process.";
        }

        private bool _processWasAbortedDueToTimeout;
        /// <exception cref="InvalidOperationException">
        /// If the process is not terminated yet.
        /// </exception>
        public bool ProcessWasAbortedDueToTimeout
        {
            get
            {
                if (this._IsDetached)
                {
                    throw new InvalidOperationException(GetDetachedNotAvailableMessage(nameof(this.ProcessWasAbortedDueToTimeout)));
                }
                if (this.CurrentExecutionState == ExecutionState.Terminated)
                {
                    return this._processWasAbortedDueToTimeout;
                }
                else
                {
                    throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.ProcessWasAbortedDueToTimeout), ExecutionState.Terminated, true));
                }
            }
            private set => this._processWasAbortedDueToTimeout = value;
        }
        private int _ExitCode;
        /// <exception cref="InvalidOperationException">
        /// If the process is not terminated yet.
        /// </exception>
        public int ExitCode
        {
            get
            {
                if (this._IsDetached)
                {
                    throw new InvalidOperationException(GetDetachedNotAvailableMessage(nameof(this.ExitCode)));
                }
                if (this.CurrentExecutionState == ExecutionState.Terminated)
                {
                    return this._ExitCode;
                }
                else
                {
                    throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.ExitCode), ExecutionState.Terminated, true));
                }
            }
            private set => this._ExitCode = value;
        }
        private int _ProcessId;
        public int ProcessId
        {
            get
            {
                if (this.CurrentExecutionState != ExecutionState.NotStarted)
                {
                    return this._ProcessId;
                }
                else
                {
                    throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.ProcessId), ExecutionState.NotStarted, false));
                }
            }
            private set => this._ProcessId = value;
        }

        private readonly IList<string> _AllStdOutLines = [];
        private string[] _AllStdOutLinesAsArray = [];
        /// <exception cref="InvalidOperationException">
        /// If the process is not terminated yet.
        /// </exception>
        public string[] AllStdOutLines
        {
            get
            {
                if (this._IsDetached)
                {
                    throw new InvalidOperationException(GetDetachedNotAvailableMessage(nameof(this.AllStdOutLines)));
                }
                if (this.CurrentExecutionState == ExecutionState.Terminated)
                {
                    return this._AllStdOutLinesAsArray;
                }
                else
                {
                    throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.AllStdOutLines), ExecutionState.Terminated, true));
                }
            }
        }
        public string[] AllStdOutLinesPartially
        {
            get
            {
                lock (this._ExecutionLockObject)
                {
                    return [.. this._AllStdOutLines];

                }
            }
        }

        private void EnqueueInformation(string rawLine)
        {
            if (this.NormalizeLine(rawLine, out string? line))
            {
                line = Utilities.GetValue(line);
                lock (this._ExecutionLockObject)
                {
                    this._AllStdOutLines.Add(line);
                }
                this.StandardOutputLineReceivedEvent?.Invoke(this, line);
                if (this.Configuration.Verbosity is Verbosity.Full or Verbosity.Verbose)
                {
                    this._NotLoggedOutputLines.Enqueue((LogLevel.Information, line));
                }
            }
        }

        private void EnqueueError(string rawLine)
        {
            if (this.NormalizeLine(rawLine, out string? line))
            {
                line = Utilities.GetValue(line);
                lock (this._ExecutionLockObject)
                {
                    this._AllStdErrLines.Add(line);
                }
                this.StandardErrorLineReceivedEvent?.Invoke(this, line);
                if (this.Configuration.Verbosity is Verbosity.Full or Verbosity.Verbose)
                {
                    this._NotLoggedOutputLines.Enqueue((LogLevel.Error, line));
                }
            }
        }

        private bool NormalizeLine(string line, out string? data)
        {
            if (line == null)
            {
                data = null;
                return false;
            }
            else
            {
                line = line.Trim();
                if (string.IsNullOrEmpty(line))
                {
                    data = null;
                    return false;
                }
                else
                {
                    data = line;
                    return true;
                }
            }
        }

        private void LogOutputImplementation()
        {
            while (this.IsRunning || !this._NotLoggedOutputLines.IsEmpty)
            {
                // The item is only peeked here and dequeued after it was logged. Otherwise the queue would already be empty while the item is still being logged,
                // so that waiting threads (which wait until the queue is empty) could continue too early and log "Finished executing program." before the last output-line.
                // This is safe because this thread is the only consumer of the queue.
                if (this._NotLoggedOutputLines.TryPeek(out (LogLevel, string) logItem))
                {
                    string message = logItem.Item2;
                    LogLevel logLevel = logItem.Item1;
                    if (this.Configuration.AdaptLogLevelDependentPrefix)
                    {
                        if (message.StartsWith("Warning: "))
                        {
                            logLevel = LogLevel.Warning;
                            message = message["Warning: ".Length..];
                        }
                        else if (message.StartsWith("Debug: "))
                        {
                            logLevel = LogLevel.Debug;
                            message = message["Debug: ".Length..];
                        }
                        else if (message.StartsWith("Diagnostic: "))
                        {
                            logLevel = LogLevel.Trace;
                            message = message["Diagnostic: ".Length..];
                        }
                    }
                    this.LogObject.Log(message, logLevel);
                    this._NotLoggedOutputLines.TryDequeue(out _);
                }
                Thread.Sleep(10);
            }
        }

        /// <remarks>
        /// An object of this type owns the program which it executed synchronously or asynchronously (not detached), so
        /// this ends that program if it is still running, see <see cref="Terminate"/>. A program which was executed
        /// detached (<see cref="RunAsynchronously.RunDetached"/>) is not owned by this object and keeps running.
        /// </remarks>
        public void Dispose()
        {
            if (this.CurrentExecutionState == ExecutionState.NotStarted)
            {
                return;
            }
            if (this._IsDetached)
            {
                // A detached process is not owned by this executor and must keep running after dispose.
                return;
            }
            this.Terminate();
        }

        /// <summary>
        /// Ends the executed program and every program which was started by it.
        /// </summary>
        /// <remarks>
        /// When this returns then the program is ended and the result of the execution is available. Calling this for a
        /// program which is already ended does nothing.
        /// </remarks>
        /// <exception cref="InvalidOperationException">
        /// If the program was not started yet.
        /// </exception>
        public void Terminate()
        {
            if (this.CurrentExecutionState == ExecutionState.NotStarted)
            {
                throw new InvalidOperationException(this.GetInvalidOperationDueToNotTerminatedMessageByMembername(nameof(this.Terminate), ExecutionState.NotStarted, false));
            }
            if (this._IsDetached)
            {
                throw new InvalidOperationException("A detached execution can not be terminated by the executor.");
            }
            lock (this._ProcessLockObject)
            {
                if (this._ProcessIsDisposed)
                {
                    return;
                }
                if (this.Configuration.Verbosity != Verbosity.Quiet)
                {
                    this.LogObject.Log($"Terminate '{this.Configuration.Title}'.", LogLevel.Debug);
                }
                this._Process.Kill(true);
            }
            this.WaitUntilTerminated();
        }
    }
    /// <summary>
    /// This enum contains the verbosity-level for <see cref="ExternalProgramExecutor"/>.
    /// </summary>
    public enum Verbosity
    {
        /// <summary>
        /// No output will be logged.
        /// </summary>
        Quiet = 0,
        /// <summary>
        /// If the exitcode of the executed program is not 0 then the StdErr will be logged.
        /// This is supposed to be the default verbosity-level.
        /// </summary>
        Normal = 1,
        /// <summary>
        /// Logs and prints StdOut and StdErr of the executed program in realtime.
        /// </summary>
        Full = 2,
        /// <summary>
        /// Same as <see cref="Full"/> but with some more information added by <see cref="ExternalProgramExecutor"/>.
        /// </summary>
        Verbose = 3,
    }
    public enum ExecutionState
    {
        NotStarted = 0,
        Running = 1,
        Terminated = 2
    }
}