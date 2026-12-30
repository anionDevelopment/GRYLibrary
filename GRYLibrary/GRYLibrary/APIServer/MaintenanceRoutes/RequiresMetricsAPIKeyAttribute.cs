using GRYLibrary.Core.APIServer.Settings;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace GRYLibrary.Core.APIServer.MaintenanceRoutes
{
    /// <summary>
    /// Only allows requests which contain <see cref="IMaintenanceRoutesInformation.MetricsAPIKey"/> as bearer-token.
    /// Other requests are rejected with the status-code 401 without stating the reason.
    /// </summary>
    /// <remarks>
    /// The attribute is bound to the action and not to the path, so another spelling of the path does not bypass it, and it is inherited when a derived controller overrides the action.
    /// It runs before the action, so the response does not reveal whether the endpoint is enabled.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, Inherited = true)]
    public sealed class RequiresMetricsAPIKeyAttribute : Attribute, IAuthorizationFilter
    {
        private const string Scheme = "Bearer";

        /// <inheritdoc />
        public void OnAuthorization(AuthorizationFilterContext context)
        {
            IServiceProvider services = context.HttpContext.RequestServices;
            string apiKey = services.GetRequiredService<IMaintenanceRoutesInformation>().MetricsAPIKey;
            bool isAllowed = string.IsNullOrWhiteSpace(apiKey)
                ? !IsAPIKeyRequired(services.GetRequiredService<IApplicationConstants>())
                : IsValid(GetBearerToken(context.HttpContext.Request), apiKey);
            if (!isAllowed)
            {
                context.HttpContext.Response.Headers.WWWAuthenticate = Scheme;
                context.Result = new UnauthorizedResult();
            }
        }

        private static bool IsAPIKeyRequired(IApplicationConstants applicationConstants)
        {
            return applicationConstants.HostMaintenanceInformation is HostMaintenanceRoutes hostMaintenanceRoutes && hostMaintenanceRoutes.MetricsRequireAPIKey;
        }

        private static string? GetBearerToken(HttpRequest request)
        {
            return AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out AuthenticationHeaderValue? header) && string.Equals(header.Scheme, Scheme, StringComparison.OrdinalIgnoreCase)
                ? header.Parameter
                : null;
        }

        /// <remarks>The hashes are compared, so that the duration of the comparison reveals neither the content nor the length of the api-key.</remarks>
        private static bool IsValid(string? givenAPIKey, string apiKey)
        {
            return givenAPIKey != null && CryptographicOperations.FixedTimeEquals(Hash(givenAPIKey), Hash(apiKey));
        }

        private static byte[] Hash(string value)
        {
            return SHA256.HashData(Encoding.UTF8.GetBytes(value));
        }
    }
}
