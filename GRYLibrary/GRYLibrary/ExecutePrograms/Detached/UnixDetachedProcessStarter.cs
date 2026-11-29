using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Threading;

namespace GRYLibrary.Core.ExecutePrograms.Detached
{
    /// <summary>
    /// Starts a program detached on Linux and macOS using <c>posix_spawn</c> with the <c>POSIX_SPAWN_SETSID</c>-flag, so
    /// that the started process becomes the leader of a new session (detached from the executor's process-group and
    /// controlling-terminal) and keeps running independently after the executor ends.
    /// </summary>
    /// <remarks>
    /// <c>POSIX_SPAWN_SETSID</c> requires glibc 2.26 or later on Linux and macOS 10.15 or later; its numeric value
    /// differs between the two platforms. Setting the working-directory requires <c>posix_spawn_file_actions_addchdir_np</c>
    /// (glibc 2.29 or later, macOS 10.15 or later).
    /// </remarks>
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("osx")]
    internal sealed class UnixDetachedProcessStarter : IDetachedProcessStarter
    {
        private const short PosixSpawnSetsidLinux = 0x0080;
        private const short PosixSpawnSetsidMacOs = 0x0400;
        private const int NativeStructureBufferSize = 1024;
        private const string NullDevice = "/dev/null";
        private const int OpenReadOnly = 0;
        private const int OpenWriteOnly = 1;
        private const int StandardInputFileDescriptor = 0;
        private const int StandardOutputFileDescriptor = 1;
        private const int StandardErrorFileDescriptor = 2;

        public int StartDetached(string program, string argument, string workingDirectory, bool createWindow, IReadOnlyDictionary<string, string> additionalEnvironmentVariables)
        {
            short setsidFlag = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? PosixSpawnSetsidMacOs : PosixSpawnSetsidLinux;
            // The vectors are marshalled manually because the runtime can not marshal a string-array with UTF-8-elements.
            IntPtr[] argumentVector = ToNullTerminatedUtf8Vector(BuildArgumentVector(program, argument));
            IntPtr[] environmentVector = ToNullTerminatedUtf8Vector(BuildEnvironmentVector(additionalEnvironmentVariables));
            IntPtr attributes = Marshal.AllocHGlobal(NativeStructureBufferSize);
            IntPtr fileActions = Marshal.AllocHGlobal(NativeStructureBufferSize);
            try
            {
                ZeroMemory(attributes, NativeStructureBufferSize);
                ZeroMemory(fileActions, NativeStructureBufferSize);
                CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnAttributesInitialize(attributes), nameof(UnixSpawnNativeMethods.PosixSpawnAttributesInitialize), program);
                try
                {
                    CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnAttributesSetFlags(attributes, setsidFlag), nameof(UnixSpawnNativeMethods.PosixSpawnAttributesSetFlags), program);
                    CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnFileActionsInitialize(fileActions), nameof(UnixSpawnNativeMethods.PosixSpawnFileActionsInitialize), program);
                    try
                    {
                        // The detached process must not keep the standard-streams of the current process open.
                        CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnFileActionsAddOpen(fileActions, StandardInputFileDescriptor, NullDevice, OpenReadOnly, 0), nameof(UnixSpawnNativeMethods.PosixSpawnFileActionsAddOpen), program);
                        CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnFileActionsAddOpen(fileActions, StandardOutputFileDescriptor, NullDevice, OpenWriteOnly, 0), nameof(UnixSpawnNativeMethods.PosixSpawnFileActionsAddOpen), program);
                        CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnFileActionsAddOpen(fileActions, StandardErrorFileDescriptor, NullDevice, OpenWriteOnly, 0), nameof(UnixSpawnNativeMethods.PosixSpawnFileActionsAddOpen), program);
                        CheckNativeResult(UnixSpawnNativeMethods.PosixSpawnFileActionsAddChangeDirectory(fileActions, workingDirectory), nameof(UnixSpawnNativeMethods.PosixSpawnFileActionsAddChangeDirectory), program);
                        CheckNativeResult(UnixSpawnNativeMethods.PosixSpawn(out int processId, program, fileActions, attributes, argumentVector, environmentVector), nameof(UnixSpawnNativeMethods.PosixSpawn), program);
                        StartReaping(processId);
                        return processId;
                    }
                    finally
                    {
                        UnixSpawnNativeMethods.PosixSpawnFileActionsDestroy(fileActions);
                    }
                }
                finally
                {
                    UnixSpawnNativeMethods.PosixSpawnAttributesDestroy(attributes);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(fileActions);
                Marshal.FreeHGlobal(attributes);
                FreeVector(environmentVector);
                FreeVector(argumentVector);
            }
        }

        /// <summary>
        /// Waits in the background until the started process ended and then collects its exit-status.
        /// </summary>
        /// <remarks>
        /// <c>posix_spawn</c> creates a child-process of the current process. Without collecting its exit-status the ended
        /// process would stay as zombie-process until the current process ends, and a zombie-process can not be
        /// distinguished from a running process by its process-id. The thread is a background-thread so that it never keeps
        /// the current process alive; when the current process ends then the started process is adopted by the init-process.
        /// </remarks>
        private static void StartReaping(int processId)
        {
            Thread reaper = new(() => UnixSpawnNativeMethods.WaitForProcess(processId, out int _, 0))
            {
                IsBackground = true,
                Name = $"Reaper for detached process {processId}",
            };
            reaper.Start();
        }

        private static List<string> BuildArgumentVector(string program, string argument)
        {
            List<string> argumentVector = new() { program };
            foreach (string singleArgument in CommandLineArgumentParser.Parse(argument))
            {
                argumentVector.Add(singleArgument);
            }
            return argumentVector;
        }

        private static List<string> BuildEnvironmentVector(IReadOnlyDictionary<string, string> additionalEnvironmentVariables)
        {
            // On unix-based operating-systems environment-variable names are case-sensitive.
            IDictionary<string, string> mergedEnvironment = EnvironmentVariableMerger.MergeWithCurrentEnvironment(additionalEnvironmentVariables, caseInsensitiveNames: false);
            List<string> environmentVector = new();
            foreach (KeyValuePair<string, string> environmentVariable in mergedEnvironment)
            {
                environmentVector.Add($"{environmentVariable.Key}={environmentVariable.Value}");
            }
            return environmentVector;
        }

        /// <remarks>
        /// <c>posix_spawn</c> requires null-terminated vectors, so the last element of the result is <see cref="IntPtr.Zero"/>.
        /// The elements of the result must be freed using <see cref="FreeVector"/>.
        /// </remarks>
        private static IntPtr[] ToNullTerminatedUtf8Vector(List<string> values)
        {
            IntPtr[] result = new IntPtr[values.Count + 1];
            for (int index = 0; index < values.Count; index++)
            {
                result[index] = Marshal.StringToCoTaskMemUTF8(values[index]);
            }
            result[values.Count] = IntPtr.Zero;
            return result;
        }

        private static void FreeVector(IntPtr[] vector)
        {
            foreach (IntPtr element in vector)
            {
                Marshal.FreeCoTaskMem(element);
            }
        }

        private static void CheckNativeResult(int nativeResult, string nativeFunctionName, string program)
        {
            if (nativeResult != 0)
            {
                throw new InvalidOperationException($"The detached process '{program}' could not be started: '{nativeFunctionName}' returned the error-number {nativeResult}.");
            }
        }

        private static void ZeroMemory(IntPtr buffer, int length)
        {
            for (int offset = 0; offset < length; offset++)
            {
                Marshal.WriteByte(buffer, offset, 0);
            }
        }
    }
}
