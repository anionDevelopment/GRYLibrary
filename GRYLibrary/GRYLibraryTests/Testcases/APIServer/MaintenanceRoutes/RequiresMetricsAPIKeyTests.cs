using GRYLibrary.Core.APIServer.ConcreteEnvironments;
using GRYLibrary.Core.APIServer.ExecutionModes;
using GRYLibrary.Core.APIServer.MaintenanceRoutes;
using GRYLibrary.Core.APIServer.Services.Init;
using GRYLibrary.Core.APIServer.Settings;
using GRYLibrary.Core.APIServer.Utilities;
using GRYLibrary.Core.APIServer.Utilities.InitializationStates;
using GRYLibrary.Core.Misc;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace GRYLibrary.Tests.Testcases.APIServer.MaintenanceRoutes
{
    /// <summary>Requests the real route, because the protection must also work for the routing and the controller-activation of ASP.NET Core.</summary>
    [TestClass]
    public class RequiresMetricsAPIKeyTests
    {
        private const string MetricsRoute = "/API/Other/Maintenance/Metrics";
        private const string APIKey = "example-api-key";

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        [DataRow("Bearer example-api-key")]
        [DataRow("bearer example-api-key")]
        public async Task ValidAPIKeyIsAccepted(string authorization)
        {
            //act
            (HttpStatusCode statusCode, string content) = await RequestMetrics(APIKey, true, authorization);

            //assert
            Assert.AreEqual(HttpStatusCode.OK, statusCode);
            Assert.Contains("# TYPE", content);
        }

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        [DataRow(null)]
        [DataRow("Bearer")]
        [DataRow("Bearer wrong")]
        [DataRow("Bearer example-api-ke")]
        [DataRow("Bearer example-api-key2")]
        [DataRow("Bearer Example-Api-Key")]
        [DataRow("Basic example-api-key")]
        [DataRow("example-api-key")]
        public async Task MissingOrWrongAPIKeyIsRejected(string? authorization)
        {
            foreach (bool isRequired in new bool[] { true, false })
            {
                //act
                (HttpStatusCode statusCode, string content) = await RequestMetrics(APIKey, isRequired, authorization);

                //assert
                AssertIsRejected(statusCode, content);
            }
        }

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        [DataRow("", null)]
        [DataRow("", "Bearer")]
        [DataRow("  ", "Bearer   ")]
        [DataRow("", "Bearer example-api-key")]
        public async Task EveryRequestIsRejectedIfRequiredAPIKeyIsNotConfigured(string configuredAPIKey, string? authorization)
        {
            //act
            (HttpStatusCode statusCode, string content) = await RequestMetrics(configuredAPIKey, true, authorization);

            //assert
            AssertIsRejected(statusCode, content);
        }

        /// <summary>Existing applications must not lose their metrics by an update of the library.</summary>
        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        public async Task MetricsAreReturnedWithoutAPIKeyByDefault()
        {
            //act
            (HttpStatusCode statusCode, _) = await RequestMetrics(new MaintenanceRoutesInformation().MetricsAPIKey, new HostMaintenanceRoutes().MetricsRequireAPIKey, null);

            //assert
            Assert.AreEqual(HttpStatusCode.OK, statusCode);
        }

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        [DataRow("/api/other/maintenance/metrics")]
        [DataRow("/API/Other/Maintenance/Metrics/")]
        [DataRow("/API/Other/Maintenance/%4Detrics")]
        public async Task OtherSpellingOfPathDoesNotBypassProtection(string route)
        {
            //act
            (HttpStatusCode statusCode, string content) = await RequestMetrics(APIKey, true, null, route: route);

            //assert
            AssertIsRejected(statusCode, content);
        }

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        public async Task OverriddenActionIsProtectedToo()
        {
            //act
            (HttpStatusCode statusCode, string content) = await RequestMetrics(APIKey, true, null, controllerType: typeof(DerivedController));

            //assert
            AssertIsRejected(statusCode, content);
        }

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        public async Task DisabledEndpointIsOnlyRevealedWithValidAPIKey()
        {
            //act
            (HttpStatusCode statusCodeWithAPIKey, _) = await RequestMetrics(APIKey, true, $"Bearer {APIKey}", isEnabled: false);
            (HttpStatusCode statusCodeWithoutAPIKey, string content) = await RequestMetrics(APIKey, true, null, isEnabled: false);

            //assert
            Assert.AreEqual(HttpStatusCode.NotFound, statusCodeWithAPIKey);
            AssertIsRejected(statusCodeWithoutAPIKey, content);
        }

        [TestMethod]
        [TestProperty(nameof(TestKind), nameof(TestKind.IntegrationTest))]
        public async Task OtherMaintenanceRoutesDoNotRequireAPIKey()
        {
            //act
            (HttpStatusCode statusCode, _) = await RequestMetrics(APIKey, true, null, route: "/API/Other/Maintenance/AvailabilityCheck");

            //assert
            Assert.AreEqual(HttpStatusCode.OK, statusCode);
        }

        private static void AssertIsRejected(HttpStatusCode statusCode, string content)
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, statusCode);
            Assert.DoesNotContain("# TYPE", content);
            Assert.DoesNotContain(APIKey, content);
        }

        private static async Task<(HttpStatusCode StatusCode, string Content)> RequestMetrics(string configuredAPIKey, bool isAPIKeyRequired, string? authorization, bool isEnabled = true, string route = MetricsRoute, Type? controllerType = null)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            IApplicationConstants constants = new ApplicationConstants<object>("Test", "Test", Version3.Parse("1.0.0"), RunProgram.Instance, Development.Instance, new object())
            {
                HostMaintenanceInformation = new HostMaintenanceRoutes() { MetricsRequireAPIKey = isAPIKeyRequired }
            };
            builder.Services.AddSingleton(constants);
            builder.Services.AddSingleton<IMaintenanceRoutesInformation>(new MaintenanceRoutesInformation() { EnableEndpointMetrics = isEnabled, MetricsAPIKey = configuredAPIKey });
            builder.Services.AddSingleton<IHealthCheck, HealthCheckStub>();
            builder.Services.AddSingleton<IInitializationService, InitializationServiceStub>();
            builder.Services.AddControllers().ConfigureApplicationPartManager(manager =>
            {
                manager.FeatureProviders.Clear();
                manager.FeatureProviders.Add(new SingleControllerProvider(controllerType ?? typeof(MaintenanceRoutesController)));
            });
            await using WebApplication application = builder.Build();
            application.Urls.Add("http://127.0.0.1:0");
            application.MapControllers();
            await application.StartAsync();
            using HttpClient client = new HttpClient();
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, application.Urls.Single() + route);
            if (authorization != null)
            {
                request.Headers.TryAddWithoutValidation("Authorization", authorization);
            }
            using HttpResponseMessage response = await client.SendAsync(request);
            return (response.StatusCode, await response.Content.ReadAsStringAsync());
        }

        private sealed class SingleControllerProvider(Type controllerType) : IApplicationFeatureProvider<ControllerFeature>
        {
            public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
            {
                feature.Controllers.Add(controllerType.GetTypeInfo());
            }
        }

        private sealed class HealthCheckStub : IHealthCheck
        {
            public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(HealthCheckResult.Healthy());
            }
        }

        private sealed class InitializationServiceStub : IInitializationService
        {
            public InitializationState GetInitializationState()
            {
                return new Initialized();
            }
        }

        public class DerivedController : MaintenanceRoutesController
        {
            public DerivedController(IApplicationConstants configuration, IMaintenanceRoutesInformation maintenanceRoutesInformation, IEnumerable<EndpointDataSource> endpointSources, IHealthCheck healthCheck, IInitializationService initializationService) : base(configuration, maintenanceRoutesInformation, endpointSources, healthCheck, initializationService)
            {
            }

            public override IActionResult Metrics()
            {
                return this.Ok("# TYPE");
            }
        }
    }
}
