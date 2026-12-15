using System.Reflection;

namespace GRYLibrary.Core.APIServer.Utilities
{
    /// <summary>
    /// Decides whether an access-token with restricted permissions is permitted to call an action.
    /// The requirements of an action are declared by <see cref="ReadOnlyOperationAttribute"/> and <see cref="RetrievesSensitiveDataAttribute"/>.
    /// </summary>
    public static class AccessTokenPermissionCheck
    {
        /// <summary>Returns whether the action modifies data.</summary>
        /// <param name="action">The method of the controller which implements the action.</param>
        /// <returns><see langword="true"/> if the action is not marked with <see cref="ReadOnlyOperationAttribute"/>.</returns>
        public static bool ModifiesData(MethodInfo action)
        {
            return action.GetCustomAttribute<ReadOnlyOperationAttribute>(true) == null;
        }

        /// <summary>Returns whether the action returns sensitive data.</summary>
        /// <param name="action">The method of the controller which implements the action.</param>
        /// <returns><see langword="true"/> if the action is marked with <see cref="RetrievesSensitiveDataAttribute"/>.</returns>
        public static bool RetrievesSensitiveData(MethodInfo action)
        {
            return action.GetCustomAttribute<RetrievesSensitiveDataAttribute>(true) != null;
        }

        /// <summary>Returns whether an access-token with the given permissions is permitted to call the action.</summary>
        /// <param name="action">The method of the controller which implements the action.</param>
        /// <param name="permissions">The permissions of the access-token.</param>
        /// <returns><see langword="true"/> if every permission which the action requires is granted.</returns>
        public static bool IsPermitted(MethodInfo action, AccessTokenPermissions permissions)
        {
            if (ModifiesData(action) && !permissions.IsAllowedToModify)
            {
                return false;
            }
            if (RetrievesSensitiveData(action) && !permissions.IsAllowedToRetrieveSensitiveData)
            {
                return false;
            }
            return true;
        }
    }
}
