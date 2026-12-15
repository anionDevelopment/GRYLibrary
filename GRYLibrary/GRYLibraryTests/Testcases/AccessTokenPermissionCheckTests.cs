using GRYLibrary.Core.APIServer.Utilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Reflection;

namespace GRYLibrary.Tests.Testcases
{
    [TestClass]
    public class AccessTokenPermissionCheckTests
    {
        private sealed class ExampleController
        {
            [ReadOnlyOperation]
            public void Read()
            {
            }

            [ReadOnlyOperation]
            [RetrievesSensitiveData]
            public void ReadSensitive()
            {
            }

            public void Modify()
            {
            }

            [RetrievesSensitiveData]
            public void ModifyAndReadSensitive()
            {
            }
        }

        private static MethodInfo GetAction(string name)
        {
            return typeof(ExampleController).GetMethod(name)!;
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        [DataRow(nameof(ExampleController.Read), false, false, true)]
        [DataRow(nameof(ExampleController.Read), true, true, true)]
        [DataRow(nameof(ExampleController.ReadSensitive), false, false, false)]
        [DataRow(nameof(ExampleController.ReadSensitive), true, false, false)]
        [DataRow(nameof(ExampleController.ReadSensitive), false, true, true)]
        [DataRow(nameof(ExampleController.Modify), false, false, false)]
        [DataRow(nameof(ExampleController.Modify), false, true, false)]
        [DataRow(nameof(ExampleController.Modify), true, false, true)]
        [DataRow(nameof(ExampleController.ModifyAndReadSensitive), true, false, false)]
        [DataRow(nameof(ExampleController.ModifyAndReadSensitive), false, true, false)]
        [DataRow(nameof(ExampleController.ModifyAndReadSensitive), true, true, true)]
        public void IsPermittedTest(string action, bool isAllowedToModify, bool isAllowedToRetrieveSensitiveData, bool expectedResult)
        {
            // arrange
            AccessTokenPermissions permissions = new AccessTokenPermissions(isAllowedToModify, isAllowedToRetrieveSensitiveData);

            // act
            bool actualResult = AccessTokenPermissionCheck.IsPermitted(GetAction(action), permissions);

            // assert
            Assert.AreEqual(expectedResult, actualResult);
        }

        [TestMethod]
        [TestProperty(nameof(GRYLibrary.Core.Misc.TestKind), nameof(GRYLibrary.Core.Misc.TestKind.UnitTest))]
        public void ActionWithoutAttributeIsTreatedAsModifyingAndNotSensitiveTest()
        {
            // act & assert
            Assert.IsTrue(AccessTokenPermissionCheck.ModifiesData(GetAction(nameof(ExampleController.Modify))));
            Assert.IsFalse(AccessTokenPermissionCheck.RetrievesSensitiveData(GetAction(nameof(ExampleController.Modify))));
            Assert.IsFalse(AccessTokenPermissionCheck.ModifiesData(GetAction(nameof(ExampleController.Read))));
        }
    }
}
