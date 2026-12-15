namespace GRYLibrary.Core.APIServer.Utilities
{
    /// <summary>
    /// The permissions of an access-token which restrict what a client is allowed to do with it.
    /// Every permission is a switch, and an operation is only permitted if every permission which the operation requires is granted.
    /// </summary>
    public sealed class AccessTokenPermissions
    {
        /// <summary>Whether the access-token is allowed to call operations which modify data (see <see cref="ReadOnlyOperationAttribute"/>).</summary>
        public bool IsAllowedToModify { get; }

        /// <summary>Whether the access-token is allowed to call operations which return sensitive data (see <see cref="RetrievesSensitiveDataAttribute"/>).</summary>
        public bool IsAllowedToRetrieveSensitiveData { get; }

        /// <summary>Initializes a new instance of <see cref="AccessTokenPermissions"/>.</summary>
        /// <param name="isAllowedToModify">Whether operations which modify data are allowed.</param>
        /// <param name="isAllowedToRetrieveSensitiveData">Whether operations which return sensitive data are allowed.</param>
        public AccessTokenPermissions(bool isAllowedToModify, bool isAllowedToRetrieveSensitiveData)
        {
            this.IsAllowedToModify = isAllowedToModify;
            this.IsAllowedToRetrieveSensitiveData = isAllowedToRetrieveSensitiveData;
        }
    }
}
