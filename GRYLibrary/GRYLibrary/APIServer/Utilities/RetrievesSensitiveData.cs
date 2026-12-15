using System;

namespace GRYLibrary.Core.APIServer.Utilities
{
    /// <summary>
    /// Marks the annotated action as an operation which returns sensitive data.
    /// </summary>
    /// <remarks>
    /// An action without this attribute is treated as an operation which does not return sensitive data.
    /// This is evaluated by <see cref="AccessTokenPermissionCheck"/> to decide whether a restricted access-token is permitted to call the action.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method)]
    public class RetrievesSensitiveDataAttribute : Attribute
    {
    }
}
