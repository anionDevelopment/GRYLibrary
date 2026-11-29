using System;
using System.Collections;
using System.Collections.Generic;

namespace GRYLibrary.Core.ExecutePrograms.Detached
{
    /// <summary>
    /// Merges caller-defined environment-variables onto the current process environment so that a detached process can be
    /// started with the resulting environment. Defined variables add a new entry or override an existing one; all other
    /// variables of the current process stay unchanged.
    /// </summary>
    internal static class EnvironmentVariableMerger
    {
        /// <param name="caseInsensitiveNames">
        /// Whether environment-variable names are compared case-insensitively (Windows) or case-sensitively (unix-based).
        /// </param>
        internal static IDictionary<string, string> MergeWithCurrentEnvironment(IReadOnlyDictionary<string, string> additionalEnvironmentVariables, bool caseInsensitiveNames)
        {
            Dictionary<string, string> mergedEnvironment = new(caseInsensitiveNames ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (DictionaryEntry environmentVariable in Environment.GetEnvironmentVariables())
            {
                mergedEnvironment[(string)environmentVariable.Key] = (string)environmentVariable.Value;
            }
            if (additionalEnvironmentVariables != null)
            {
                foreach (KeyValuePair<string, string> environmentVariable in additionalEnvironmentVariables)
                {
                    mergedEnvironment[environmentVariable.Key] = environmentVariable.Value;
                }
            }
            return mergedEnvironment;
        }
    }
}
