using GRYLibrary.Core.APIServer.ExecutionModes;
using GRYLibrary.Core.Logging.GeneralPurposeLogger;
using GUtilities = GRYLibrary.Core.Misc.Utilities;
using System.Threading.Tasks;
using System.Threading;
using System;
using GRYLibrary.Core.Logging.GRYLogger;
using Microsoft.Extensions.Logging;

namespace GRYLibrary.Core.APIServer.BaseServices
{
    public abstract class IteratingBackgroundService : IDisposable
    {
        public bool Enabled { get; set; }
        /// <summary>Whether the service also runs when the execution-mode is not <see cref="RunProgram"/>.</summary>
        /// <remarks>
        /// The execution-mode does not tell whether the background-services are wanted: a test-run which checks what the application really
        /// does needs them, while a test-run which only drives the api does not. Only the application knows which of both it is, so it is
        /// the application which decides this.
        /// </remarks>
        public bool RunAlsoWhenTheExecutionModeIsNotRunProgram { get; set; }
        private bool _Running;
        private readonly object _Lock = new object();
        private bool _Disposed = false;

        protected bool Running
        {
            get
            {
                lock (this._Lock)
                {
                    return this._Running;
                }
            }
            private set
            {
                lock (this._Lock)
                {
                    this._Running = value;
                }
            }
        }
        public TimeSpan AdditionalDelay { get; set; } = TimeSpan.FromSeconds(0);
        /// <summary>Whether the first execution is done directly after the start, without waiting <see cref="AdditionalDelay"/> before it.</summary>
        /// <remarks>
        /// <see cref="AdditionalDelay"/> is the pause between two executions. Without this option it is also waited before the first
        /// execution, so a service with a long pause does nothing for that long after every start of the application.
        /// </remarks>
        public bool ExecuteDirectlyAfterStart { get; set; } = false;
        protected readonly IGRYLog _Logger;
        private readonly ExecutionMode _ExecutionMode;
        protected abstract void Run();
        public IteratingBackgroundService(ExecutionMode executionMode, IGRYLog logger)
        {
            this._ExecutionMode = executionMode;
            this._Logger = logger;
        }
        public void StartAsync()
        {
            lock (this._Lock)
            {
                if (this.Running)
                {
                    this._Logger.Log($"Background-service {this.GetType().Name} was already started.", LogLevel.Information);
                    return;
                }

                if (this.ShouldBeExecuted())
                {
                    // Running must only be set when the iterating task is really started, because that
                    // task is the only place which resets it. Otherwise Stop() would wait forever for a
                    // service which never runs (e.g. when the executionmode is not RunProgram).
                    this.Running = true;
                    this._Logger.Log($"Background-service {this.GetType().Name} will be started.", LogLevel.Information);
                    Task task = Task.Run(() =>
                    {
                        Thread.CurrentThread.Name = this.GetType().Name;
                        bool isFirstIteration = true;
                        while (this.Enabled)
                        {
                            Thread.Sleep(TimeSpan.FromSeconds(1));
                            if (!(isFirstIteration && this.ExecuteDirectlyAfterStart))
                            {
                                Thread.Sleep(this.AdditionalDelay);//TODO make this interrupt if Enabled==false
                            }
                            isFirstIteration = false;
                            if (this.Enabled)
                            {
                                this._Logger.Log($"Execute {this.GetType().Name}", LogLevel.Debug, false, false, true, false, false, this.Run);
                            }
                        }
                        this.Running = false;
                    });
                }
                else
                {
                    this._Logger.Log($"Background-service {this.GetType().Name} will not be started.", LogLevel.Information);
                }
            }
        }
        public async Task Stop()
        {
            if (this.Running)
            {
                this._Logger.Log($"Background-service {this.GetType().Name} will be stopped.", LogLevel.Information);
                this.Enabled = false;
                await GUtilities.WaitUntilConditionIsTrueAsync(() => !this.Running, $"Stop backgroundservice {this.GetType().Name}");
                this.Dispose();
                this._Logger.Log($"Background-service {this.GetType().Name} is now stopped.", LogLevel.Information);
            }
        }
        public void StopAndWait()
        {
            this.Stop().Wait();
        }
        public bool ShouldBeExecuted()
        {
            if (this._ExecutionMode is not RunProgram && !this.RunAlsoWhenTheExecutionModeIsNotRunProgram)
            {
                return false;
            }
            if (!this.Enabled)
            {
                return false;
            }
            return true;
        }


        protected virtual void Dispose(bool disposing)
        {
            if (this._Disposed)
            {
                return;
            }

            if (disposing)
            {
                this.Stop();
            }

            this._Disposed = true;
        }

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        ~IteratingBackgroundService()
        {
            this.Dispose(false);
        }
    }
}
