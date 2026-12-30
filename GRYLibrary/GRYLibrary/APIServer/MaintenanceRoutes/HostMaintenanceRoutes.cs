using System;

namespace GRYLibrary.Core.APIServer.MaintenanceRoutes
{
    public class HostMaintenanceRoutes : AbstractHostMaintenanceInformation
    {
        public Type ControllerType { get; set; } = typeof(MaintenanceRoutesController);
        /// <summary>
        /// Path which is prepended to the routes of the maintenance-routes-controller.
        /// For example with the value "/MyApp" the health-check is available on "/MyApp/API/Other/Maintenance/HealthCheck".
        /// An empty value keeps the routes unchanged.
        /// </summary>
        public string RoutePrefix { get; set; } = string.Empty;
        /// <summary>
        /// Defines what happens as long as <see cref="IMaintenanceRoutesInformation.MetricsAPIKey"/> is not configured:
        /// If this value is true then every request of the metrics is rejected, otherwise the metrics are returned without an api-key.
        /// </summary>
        /// <remarks>
        /// This is a decision of the application and not of the operator, so the metrics can not become public by an incomplete configuration-file.
        /// A configured api-key is always required, independent of this value.
        /// </remarks>
        public bool MetricsRequireAPIKey { get; set; } = false;
        #region Overhead
        public override void Accept(IMaintenanceRoutesHostInformationVisitor visitor)
        {
            visitor.Handle(this);
        }

        public override T Accept<T>(IMaintenanceRoutesHostInformationVisitor<T> visitor)
        {
            return visitor.Handle(this);
        }
        #endregion
    }
}
