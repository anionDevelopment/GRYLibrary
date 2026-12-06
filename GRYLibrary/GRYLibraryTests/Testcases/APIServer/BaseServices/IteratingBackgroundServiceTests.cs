using GRYLibrary.Core.APIServer.BaseServices;
using GRYLibrary.Core.APIServer.ExecutionModes;
using GRYLibrary.Core.Logging.GRYLogger;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Diagnostics;
using System.Threading;

namespace GRYLibrary.Tests.Testcases.APIServer.BaseServices
{
    [TestClass]
    public class IteratingBackgroundServiceTests
    {
        /// <summary>The pause between two executions. It is much longer than <see cref="_ObservationTime"/>, so that an execution inside the observation-time can only be an execution without the pause before it.</summary>
        private static readonly TimeSpan _AdditionalDelay = TimeSpan.FromSeconds(8);
        private static readonly TimeSpan _ObservationTime = TimeSpan.FromSeconds(4);

        private sealed class CountingService : IteratingBackgroundService
        {
            private int _Executions;
            public int Executions => Volatile.Read(ref this._Executions);

            public CountingService(bool executeDirectlyAfterStart) : base(RunProgram.Instance, GRYLog.Create())
            {
                this.Enabled = true;
                this.AdditionalDelay = _AdditionalDelay;
                this.ExecuteDirectlyAfterStart = executeDirectlyAfterStart;
            }

            protected override void Run()
            {
                Interlocked.Increment(ref this._Executions);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void FirstExecutionIsDoneDirectlyAfterStartWhenOptionIsSet()
        {
            using CountingService service = new CountingService(true);
            try
            {
                service.StartAsync();

                Stopwatch stopwatch = Stopwatch.StartNew();
                while (service.Executions == 0 && stopwatch.Elapsed < _ObservationTime)
                {
                    Thread.Sleep(TimeSpan.FromMilliseconds(50));
                }

                Assert.AreEqual(1, service.Executions);
            }
            finally
            {
                service.StopAndWait();
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void FirstExecutionWaitsForTheAdditionalDelayWhenOptionIsNotSet()
        {
            using CountingService service = new CountingService(false);
            try
            {
                service.StartAsync();

                Thread.Sleep(_ObservationTime);

                Assert.AreEqual(0, service.Executions);
            }
            finally
            {
                service.StopAndWait();
            }
        }
    }
}
