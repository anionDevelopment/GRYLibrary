namespace GRYLibrary.Core.APIServer.MaintenanceRoutes
{
    /// <summary>
    /// Represents the configuration for <see cref="MaintenanceRoutesController"/>.
    /// </summary>
    public interface IMaintenanceRoutesInformation
    {
        public bool EnableEndpointAvailabilityCheck { get; set; }
        public bool EnableEndpointInitializationState { get; set; }
        public bool EnableEndpointCurrentVersion { get; set; }
        public bool EnableEndpointShowAllEndpoints { get; set; }
        public bool EnableEndpointHealthCheck { get; set; }
        public bool EnableEndpointMetrics { get; set; }
        /// <summary>
        /// The api-key which a request of the metrics has to contain as bearer-token in the header "Authorization". It is not valid for anything else.
        /// </summary>
        /// <remarks>
        /// If the value is empty or consists only of whitespace then <see cref="HostMaintenanceRoutes.MetricsRequireAPIKey"/> decides whether the metrics are returned without an api-key or not at all.
        /// </remarks>
        public string MetricsAPIKey { get; set; }
    }
}
