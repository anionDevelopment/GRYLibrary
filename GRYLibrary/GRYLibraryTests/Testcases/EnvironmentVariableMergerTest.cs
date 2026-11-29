using GRYLibrary.Core.ExecutePrograms.Detached;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;

namespace GRYLibrary.Tests.Testcases
{
    [TestClass]
    public class EnvironmentVariableMergerTest
    {
        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void MergeAddsADefinedVariableWhichDoesNotExistInTheCurrentEnvironment()
        {
            //arrange
            string variableName = "GRYLIBRARY_TEST_NEW_VARIABLE_" + Guid.NewGuid().ToString("N");
            Dictionary<string, string> additional = new() { { variableName, "new-value" } };

            //act
            IDictionary<string, string> result = EnvironmentVariableMerger.MergeWithCurrentEnvironment(additional, caseInsensitiveNames: false);

            //assert
            Assert.AreEqual("new-value", result[variableName]);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void MergeOverridesAnExistingVariable()
        {
            //arrange
            string variableName = "GRYLIBRARY_TEST_EXISTING_VARIABLE_" + Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable(variableName, "original");
            try
            {
                Dictionary<string, string> additional = new() { { variableName, "overridden" } };

                //act
                IDictionary<string, string> result = EnvironmentVariableMerger.MergeWithCurrentEnvironment(additional, caseInsensitiveNames: false);

                //assert
                Assert.AreEqual("overridden", result[variableName]);
            }
            finally
            {
                Environment.SetEnvironmentVariable(variableName, null);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void MergeKeepsVariablesWhichAreNotDefined()
        {
            //arrange
            string variableName = "GRYLIBRARY_TEST_KEPT_VARIABLE_" + Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable(variableName, "kept");
            try
            {
                Dictionary<string, string> additional = new() { { "GRYLIBRARY_TEST_UNRELATED_" + Guid.NewGuid().ToString("N"), "x" } };

                //act
                IDictionary<string, string> result = EnvironmentVariableMerger.MergeWithCurrentEnvironment(additional, caseInsensitiveNames: false);

                //assert
                Assert.AreEqual("kept", result[variableName]);
            }
            finally
            {
                Environment.SetEnvironmentVariable(variableName, null);
            }
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void MergeWithoutAdditionalVariablesReturnsTheCurrentEnvironment()
        {
            //arrange
            string variableName = "GRYLIBRARY_TEST_PRESENT_VARIABLE_" + Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable(variableName, "present");
            try
            {
                //act
                IDictionary<string, string> result = EnvironmentVariableMerger.MergeWithCurrentEnvironment(null, caseInsensitiveNames: false);

                //assert
                Assert.AreEqual("present", result[variableName]);
            }
            finally
            {
                Environment.SetEnvironmentVariable(variableName, null);
            }
        }
    }
}
