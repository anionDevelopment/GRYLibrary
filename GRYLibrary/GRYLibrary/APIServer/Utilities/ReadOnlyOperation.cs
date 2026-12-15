using System;

namespace GRYLibrary.Core.APIServer.Utilities
{
    /// <summary>
    /// Marks the annotated action as an operation which only reads data and does not change anything.
    /// </summary>
    /// <remarks>
    /// An action without this attribute is treated as an operation which modifies data.
    /// This is evaluated by <see cref="AccessTokenPermissionCheck"/> to decide whether a restricted access-token is permitted to call the action.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method)]
    public class ReadOnlyOperationAttribute : Attribute
    {
    }
}
