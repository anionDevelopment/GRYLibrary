using GRYLibrary.Core.Misc;
using GRYLibrary.Core.ExecutePrograms;
using GRYLibrary.Core.ExecutePrograms.WaitingStates;
using GRYLibrary.Core.Logging.GRYLogger;
using GRYLibrary.Core.Misc.CustomDisposables;
using GRYLibrary.Tests.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace GRYLibrary.Tests.Testcases
{
    [TestClass]
    public class ExternalProgramExecutorTest
    {
        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void CreateEpewArgumentStringUsesLogFileArgumentWhichIsSupportedByEpew()
        {
            //arrange
            string logFile = "/tmp/epew.log";

            //act
            string result = ExternalProgramExecutor.CreateEpewArgumentString("program", null, null, false, null, Verbosity.Normal, false, logFile, null, new RunSynchronously(), null, null, null);

            //assert
            Assert.Contains($"--LogFile \"{logFile}\"", result);
            Assert.DoesNotContain("--Logfile", result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void CreateEpewArgumentStringDoesNotContainArgumentWhichIsNotSupportedByEpew()
        {
            //arrange
            RunSynchronously waitingState = new() { ThrowErrorIfExitCodeIsNotZero = true };

            //act
            string result = ExternalProgramExecutor.CreateEpewArgumentString("program", null, null, false, null, Verbosity.Normal, false, null, null, waitingState, null, null, null);

            //assert
            Assert.DoesNotContain("ThrowErrorIfExitCodeIsNotZero", result);
            Assert.AreEqual("--Program \"program\" --Verbosity " + (int)Verbosity.Normal, result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void CreateEpewArgumentStringContainsNotSynchronousFalseForOwnedAsynchronousExecution()
        {
            //act
            string result = ExternalProgramExecutor.CreateEpewArgumentString("program", null, null, false, null, Verbosity.Normal, false, null, null, new RunAsynchronously(), null, null, null);

            //assert
            Assert.EndsWith(" --NotSynchronous False", result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void CreateEpewArgumentStringContainsNotSynchronousTrueForDetachedAsynchronousExecution()
        {
            //act
            string result = ExternalProgramExecutor.CreateEpewArgumentString("program", null, null, false, null, Verbosity.Normal, false, null, null, new RunAsynchronously() { RunDetached = true }, null, null, null);

            //assert
            Assert.EndsWith(" --NotSynchronous True", result);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestEchoWithSomeSpecialCharacter()
        {
            string testStdOut = "test \\ \" < > ' testend";
            ExternalProgramExecutor externalProgramExecutor = new("echo", '"' + testStdOut.Replace("\"", "\\\"") + '"');
            externalProgramExecutor.Run();
            Assert.AreEqual(0, externalProgramExecutor.ExitCode);
            Assert.HasCount(1, externalProgramExecutor.AllStdOutLines);
            Assert.AreEqual(testStdOut, externalProgramExecutor.AllStdOutLines[0]);
            Assert.IsEmpty(externalProgramExecutor.AllStdErrLines);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestCopyFileWithSpaceInFilename()
        {
            //arrange
            using TemporaryDirectory temporaryDirectory = new();
            string file1name = "File 1.txt";
            string file1 = Path.Combine(temporaryDirectory.TemporaryDirectoryPath, file1name);
            Core.Misc.Utilities.EnsureFileExists(file1);
            string file2name = "File 2.txt";
            string file2 = Path.Combine(temporaryDirectory.TemporaryDirectoryPath, file2name);
            Core.Misc.Utilities.AssertCondition(!File.Exists(file2));
            ExternalProgramExecutor externalProgramExecutor = new("cp", $"\"{file1name}\" \"{file2name}\"", temporaryDirectory.TemporaryDirectoryPath);

            //act
            externalProgramExecutor.Run();

            //assert
            Assert.IsTrue(File.Exists(file2));
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestCopyFileUseUmlautsAndOtherCharacterFromOtherLanguages()
        {
            //arrange
            using TemporaryDirectory temporaryDirectory = new();
            string file1name = "Sourcefile.txt";
            string file1 = Path.Combine(temporaryDirectory.TemporaryDirectoryPath, file1name);
            Core.Misc.Utilities.EnsureFileExists(file1);
            string file2name = "[SpecialCharacterTest]äöüßÄÖ'ÜÆÑçéý[_SpecialCharacterTest].txt";
            string file2 = Path.Combine(temporaryDirectory.TemporaryDirectoryPath, file2name);
            Core.Misc.Utilities.AssertCondition(!File.Exists(file2));
            ExternalProgramExecutor externalProgramExecutor = new("cp", $"\"{file1name}\" \"{file2name}\"", temporaryDirectory.TemporaryDirectoryPath);

            //act
            externalProgramExecutor.Run();

            //assert
            Assert.IsTrue(File.Exists(file2));
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestVerboseExecutionProducesExpectedStdOutLogSequence()
        {
            //arrange
            using TemporaryDirectory temporaryDirectory = new();
            GRYLog logObject = GRYLog.Create();
            logObject.Configuration.Initialize();
            logObject.Configuration.StoreProcessedLogItemsInternally = true;
            // On Windows "echo" is a built-in cmd-command and not an executable, so the test relies on "echo2" (a program which is expected to be available on developer-machines; see Hints.md).
            // On Linux and macOS the regular "echo"-executable is used.
            string echoProgram = System.OperatingSystem.IsWindows() ? "echo2" : "echo";
            ExternalProgramExecutor externalProgramExecutor = new(new ExternalProgramExecutorConfiguration()
            {
                Program = echoProgram,
                Argument = "x",
                WorkingDirectory = temporaryDirectory.TemporaryDirectoryPath,
                Verbosity = Verbosity.Verbose,
            })
            {
                LogObject = logObject
            };

            //act
            externalProgramExecutor.Run();

            //assert
            Assert.AreEqual(0, externalProgramExecutor.ExitCode);
            // The program-path and the working-directory get resolved to their full paths and the process-id is only known after the start.
            // Therefore the expected output gets built from the actually resolved values so that this test stays machine-independent.
            string resolvedProgram = externalProgramExecutor.Configuration.Program;
            string resolvedWorkingDirectory = externalProgramExecutor.Configuration.WorkingDirectory;
            int processId = externalProgramExecutor.ProcessId;
            string commandLine = $"{resolvedWorkingDirectory}>{resolvedProgram} x";

            List<string> actualLines = logObject.ProcessedLogItems.Select(logItem => logItem.PlainMessage).ToList();
            string[] expectedLines =
            [
                $"Program to execute with full path: {resolvedProgram}",
                "Program will be executed synchronously",
                "Start executing program",
                $"Program which will be executed: {commandLine}",
                $"Process-Id of started program: {processId}",
                $"Output-lines:",
                "x",
                "Finished executing program.",
                "ExternalProgramExecutor-summary:",
                "Title: ",
                $"Executed program: {commandLine}",
                $"Process-Id: {processId}",
                "Exit-code: 0",
            ];
            Assert.HasCount(expectedLines.Length + 1, actualLines);
            for (int i = 0; i < expectedLines.Length; i++)
            {
                Assert.AreEqual(expectedLines[i], actualLines[i]);
            }
            // The last line contains the (non-deterministic) execution-duration.
            Assert.StartsWith("Execution-duration: ", actualLines[^1]);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestTerminateEndsAnAsynchronouslyExecutedProgram()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningAsynchronousProgram();
            externalProgramExecutor.Run();
            int processId = externalProgramExecutor.ProcessId;
            Assert.IsTrue(ProcessIsRunning(processId));

            //act
            externalProgramExecutor.Terminate();

            //assert
            Assert.IsFalse(ProcessIsRunning(processId));
            Assert.IsFalse(externalProgramExecutor.IsRunning);
            Assert.AreEqual(ExecutionState.Terminated, externalProgramExecutor.CurrentExecutionState);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDisposeEndsAnAsynchronouslyExecutedProgram()
        {
            //arrange
            int processId;

            //act
            using (ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningAsynchronousProgram())
            {
                externalProgramExecutor.Run();
                processId = externalProgramExecutor.ProcessId;
                Assert.IsTrue(ProcessIsRunning(processId));
            }

            //assert
            Assert.IsFalse(ProcessIsRunning(processId));
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestTerminateAnAlreadyEndedProgramDoesNothing()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningAsynchronousProgram();
            externalProgramExecutor.Run();
            externalProgramExecutor.Terminate();

            //act
            externalProgramExecutor.Terminate();

            //assert
            Assert.AreEqual(ExecutionState.Terminated, externalProgramExecutor.CurrentExecutionState);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestTerminateANotStartedProgramThrowsAnException()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningAsynchronousProgram();

            //act and assert
            Assert.Throws<InvalidOperationException>(externalProgramExecutor.Terminate);
        }

        /// <remarks>
        /// The execution of an asynchronously executed program has to be completed when the program ends on its own,
        /// because otherwise its result would never become available and the resources of the execution would never be
        /// released.
        /// </remarks>
        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestAsynchronousExecutionIsCompletedWhenTheProgramEndsOnItsOwn()
        {
            //arrange
            // See the remark in TestVerboseExecutionProducesExpectedStdOutLogSequence regarding the used echo-program.
            string echoProgram = System.OperatingSystem.IsWindows() ? "echo2" : "echo";
            ExternalProgramExecutor externalProgramExecutor = new(new ExternalProgramExecutorConfiguration()
            {
                Program = echoProgram,
                Argument = "x",
                WaitingState = new RunAsynchronously(),
            });

            //act
            externalProgramExecutor.Run();

            //assert
            // The timeout is set explicitly (and much shorter than the default-timeout) so that this testcase fails
            // instead of blocking the testrun if the execution is not completed anymore.
            Core.Misc.Utilities.WaitUntilConditionIsTrue(() => externalProgramExecutor.CurrentExecutionState == ExecutionState.Terminated, TimeSpan.FromSeconds(30), "Wait until the asynchronous execution is completed");
            Assert.IsFalse(externalProgramExecutor.IsRunning);
            Assert.AreEqual(0, externalProgramExecutor.ExitCode);
            Assert.AreEqual("x", externalProgramExecutor.AllStdOutLines.Single());
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDetachedExecutionProvidesTheProcessIdAndStartsTheProgram()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningDetachedProgram();

            //act
            externalProgramExecutor.Run();

            //assert
            int processId = externalProgramExecutor.ProcessId;
            try
            {
                Assert.IsTrue(ProcessIsRunning(processId));
            }
            finally
            {
                KillProcess(processId);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDetachedProcessSurvivesDisposeOfTheExecutor()
        {
            //arrange
            int processId;

            //act
            using (ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningDetachedProgram())
            {
                externalProgramExecutor.Run();
                processId = externalProgramExecutor.ProcessId;
                Assert.IsTrue(ProcessIsRunning(processId));
            }

            //assert
            try
            {
                Assert.IsTrue(ProcessIsRunning(processId));
            }
            finally
            {
                KillProcess(processId);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDetachedExecutionDoesNotProvideAResultWhichRequiresTermination()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningDetachedProgram();
            externalProgramExecutor.Run();

            //act and assert
            try
            {
                Assert.Throws<InvalidOperationException>(() => _ = externalProgramExecutor.ExitCode);
                Assert.Throws<InvalidOperationException>(() => _ = externalProgramExecutor.AllStdOutLines);
                Assert.Throws<InvalidOperationException>(() => _ = externalProgramExecutor.AllStdErrLines);
                Assert.Throws<InvalidOperationException>(() => _ = externalProgramExecutor.ExecutionDuration);
                Assert.Throws<InvalidOperationException>(() => _ = externalProgramExecutor.ProcessWasAbortedDueToTimeout);
            }
            finally
            {
                KillProcess(externalProgramExecutor.ProcessId);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDetachedExecutionCanNotBeTerminatedByTheExecutor()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = CreateExecutorForALongRunningDetachedProgram();
            externalProgramExecutor.Run();

            //act and assert
            try
            {
                Assert.Throws<InvalidOperationException>(externalProgramExecutor.Terminate);
            }
            finally
            {
                KillProcess(externalProgramExecutor.ProcessId);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDetachedExecutionCombinedWithAUserThrowsAnException()
        {
            //arrange
            (string program, string argument) = TestUtilities.GetLongRunningProgram(60);
            ExternalProgramExecutor externalProgramExecutor = new(new ExternalProgramExecutorConfiguration()
            {
                Program = program,
                Argument = argument,
                User = "someuser",
                Password = "somepassword",
                WaitingState = new RunAsynchronously() { RunDetached = true },
            });

            //act and assert
            Assert.Throws<ArgumentException>(externalProgramExecutor.Run);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestSynchronousExecutionPassesDefinedEnvironmentVariableToTheChildProcess()
        {
            //arrange
            bool isWindows = System.OperatingSystem.IsWindows();
            string program = isWindows ? "cmd" : "sh";
            string argument = isWindows ? "/c echo %MYENVVAR%" : "-c \"echo $MYENVVAR\"";
            ExternalProgramExecutor externalProgramExecutor = new(new ExternalProgramExecutorConfiguration()
            {
                Program = program,
                Argument = argument,
                EnvironmentVariables = new Dictionary<string, string>() { { "MYENVVAR", "injected_value_123" } },
            });

            //act
            externalProgramExecutor.Run();

            //assert
            Assert.AreEqual(0, externalProgramExecutor.ExitCode);
            Assert.AreEqual("injected_value_123", externalProgramExecutor.AllStdOutLines.Single());
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestSynchronousExecutionKeepsInheritedEnvironmentVariableWhichIsNotDefined()
        {
            //arrange
            string variableName = $"GRYLIBRARYTEST_INHERITED_{Guid.NewGuid():N}";
            System.Environment.SetEnvironmentVariable(variableName, "inherited_value");
            try
            {
                ExternalProgramExecutor externalProgramExecutor = new(CreateConfigurationWhichPrintsEnvironmentVariable(variableName));
                externalProgramExecutor.Configuration.EnvironmentVariables = new Dictionary<string, string>() { { "MYENVVAR", "injected_value_123" } };

                //act
                externalProgramExecutor.Run();

                //assert
                Assert.AreEqual(0, externalProgramExecutor.ExitCode);
                Assert.AreEqual("inherited_value", externalProgramExecutor.AllStdOutLines.Single());
            }
            finally
            {
                System.Environment.SetEnvironmentVariable(variableName, null);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestSynchronousExecutionOverridesInheritedEnvironmentVariableWithDefinedValue()
        {
            //arrange
            string variableName = $"GRYLIBRARYTEST_OVERRIDDEN_{Guid.NewGuid():N}";
            System.Environment.SetEnvironmentVariable(variableName, "inherited_value");
            try
            {
                ExternalProgramExecutor externalProgramExecutor = new(CreateConfigurationWhichPrintsEnvironmentVariable(variableName));
                externalProgramExecutor.Configuration.EnvironmentVariables = new Dictionary<string, string>() { { variableName, "overridden_value" } };

                //act
                externalProgramExecutor.Run();

                //assert
                Assert.AreEqual(0, externalProgramExecutor.ExitCode);
                Assert.AreEqual("overridden_value", externalProgramExecutor.AllStdOutLines.Single());
            }
            finally
            {
                System.Environment.SetEnvironmentVariable(variableName, null);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestAsynchronousExecutionPassesDefinedEnvironmentVariableToTheChildProcess()
        {
            //arrange
            ExternalProgramExecutor externalProgramExecutor = new(CreateConfigurationWhichPrintsEnvironmentVariable("MYENVVAR"));
            externalProgramExecutor.Configuration.EnvironmentVariables = new Dictionary<string, string>() { { "MYENVVAR", "async_env_value" } };
            externalProgramExecutor.Configuration.WaitingState = new RunAsynchronously();

            //act
            externalProgramExecutor.Run();
            externalProgramExecutor.WaitUntilTerminated();

            //assert
            Assert.AreEqual(0, externalProgramExecutor.ExitCode);
            Assert.AreEqual("async_env_value", externalProgramExecutor.AllStdOutLines.Single());
        }

        private static ExternalProgramExecutorConfiguration CreateConfigurationWhichPrintsEnvironmentVariable(string variableName)
        {
            bool isWindows = System.OperatingSystem.IsWindows();
            return new ExternalProgramExecutorConfiguration()
            {
                Program = isWindows ? "cmd" : "sh",
                Argument = isWindows ? $"/c echo %{variableName}%" : $"-c \"echo ${variableName}\"",
            };
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestDetachedExecutionPassesDefinedEnvironmentVariableToTheChildProcess()
        {
            //arrange
            using TemporaryDirectory temporaryDirectory = new();
            string outputFile = Path.Combine(temporaryDirectory.TemporaryDirectoryPath, "env.txt");
            bool isWindows = System.OperatingSystem.IsWindows();
            string program = isWindows ? "cmd" : "sh";
            string argument = isWindows
                ? $"/c echo %MYENVVAR%>\"{outputFile}\""
                : $"-c \"echo $MYENVVAR > '{outputFile}'\"";
            ExternalProgramExecutor externalProgramExecutor = new(new ExternalProgramExecutorConfiguration()
            {
                Program = program,
                Argument = argument,
                EnvironmentVariables = new Dictionary<string, string>() { { "MYENVVAR", "detached_env_value" } },
                WaitingState = new RunAsynchronously() { RunDetached = true },
            });

            //act
            externalProgramExecutor.Run();

            //assert
            Core.Misc.Utilities.WaitUntilConditionIsTrue(() => File.Exists(outputFile) && new FileInfo(outputFile).Length > 0, TimeSpan.FromSeconds(30), "Wait until the detached process wrote the environment-variable to the file");
            Assert.AreEqual("detached_env_value", File.ReadAllText(outputFile).Trim());
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.IntegrationTest))]
        public void TestStandardOutputLineReceivedEventIsRaisedForEachLine()
        {
            //arrange
            bool isWindows = System.OperatingSystem.IsWindows();
            string program = isWindows ? "cmd" : "sh";
            string argument = isWindows
                ? "/c echo line1& echo line2& echo line3"
                : "-c \"echo line1; echo line2; echo line3\"";
            ExternalProgramExecutor externalProgramExecutor = new(new ExternalProgramExecutorConfiguration()
            {
                Program = program,
                Argument = argument,
            });
            List<string> receivedLines = new();
            object receivedLinesLock = new();
            externalProgramExecutor.StandardOutputLineReceivedEvent += (sender, line) =>
            {
                lock (receivedLinesLock)
                {
                    receivedLines.Add(line);
                }
            };

            //act
            externalProgramExecutor.Run();

            //assert
            Assert.AreEqual(0, externalProgramExecutor.ExitCode);
            CollectionAssert.AreEqual(new List<string>() { "line1", "line2", "line3" }, receivedLines);
            CollectionAssert.AreEqual(externalProgramExecutor.AllStdOutLines, receivedLines);
        }

        private static ExternalProgramExecutor CreateExecutorForALongRunningDetachedProgram()
        {
            (string program, string argument) = TestUtilities.GetLongRunningProgram(60);
            return new ExternalProgramExecutor(new ExternalProgramExecutorConfiguration()
            {
                Program = program,
                Argument = argument,
                WaitingState = new RunAsynchronously() { RunDetached = true },
            });
        }

        /// <remarks>
        /// A detached process is not owned by its executor, so a testcase which starts one must end it itself to not leak
        /// a running process into the rest of the testrun.
        /// </remarks>
        private static void KillProcess(int processId)
        {
            try
            {
                using Process process = Process.GetProcessById(processId);
                process.Kill(true);
                process.WaitForExit();
            }
            catch (ArgumentException)
            {
                // The process is already gone; nothing has to be killed.
            }
        }

        private static ExternalProgramExecutor CreateExecutorForALongRunningAsynchronousProgram()
        {
            (string program, string argument) = TestUtilities.GetLongRunningProgram(60);
            return new ExternalProgramExecutor(new ExternalProgramExecutorConfiguration()
            {
                Program = program,
                Argument = argument,
                WaitingState = new RunAsynchronously(),
            });
        }

        /// <remarks>
        /// This asks the operating-system and not the <see cref="ExternalProgramExecutor"/>, because the point of the
        /// testcases which use this is that the executed program itself is really ended and not only that the execution
        /// is bookkept as ended.
        /// </remarks>
        private static bool ProcessIsRunning(int processId)
        {
            Process[] processes = Process.GetProcesses();
            try
            {
                return processes.Any(process => process.Id == processId);
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }
    }
}