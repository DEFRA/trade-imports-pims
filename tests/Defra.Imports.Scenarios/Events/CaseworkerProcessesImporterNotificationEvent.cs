namespace Defra.Imports.Scenarios.Events
{
    using System;
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Microsoft.Extensions.Logging;
    using ScenarioBuilder;

    /// <summary>
    /// An event for a caseworker processing a submitted Importer Notification.
    /// </summary>
    /// <param name="eventId">The event ID.</param>
    /// <param name="clientFactory">The service client factory.</param>
    /// <param name="logger">The logger.</param>
    public class CaseworkerProcessesImporterNotificationEvent(string eventId, ServiceClientFactory clientFactory, ILogger<CaseworkerProcessesImporterNotificationEvent> logger)
        : Event(eventId)
    {
        private readonly ServiceClientFactory clientFactory = clientFactory;
        private readonly ILogger<CaseworkerProcessesImporterNotificationEvent> logger = logger;

        private defraimp_noncompliancetypenotification? nonComplianceType;

        /// <inheritdoc/>
        public override async Task ExecuteAsync(ScenarioContext context)
        {
            var importerNotificationId = context.Get<LogicAppSubmitsImporterNotificationEvent.Info>(nameof(LogicAppSubmitsImporterNotificationEvent))?.ImporterNotificationId ?? Guid.Empty;

            if (importerNotificationId == Guid.Empty)
            {
                throw new InvalidOperationException($"An Importer Notification must be submitted before executing {nameof(CaseworkerProcessesImporterNotificationEvent)}.");
            }

            if (this.nonComplianceType.HasValue)
            {
                this.logger.LogInformation("Caseworker processing Importer Notification {ImporterNotificationId}.", importerNotificationId);

                // Not disposed here: GetClientAsync returns a client owned and cached by the factory for the
                // scenario's lifetime, released when the factory itself is disposed at the end of the scenario.
                var client = await this.clientFactory.GetClientAsync(Persona.Caseworker);
                await client.UpdateAsync(new defraimp_ImporterNotification
                {
                    Id = importerNotificationId,
                    defraimp_TypeofNonCompliance = this.nonComplianceType.Value,
                }).ConfigureAwait(false);
            }

            context.Set(nameof(CaseworkerProcessesImporterNotificationEvent), new Info
            {
                ImporterNotificationId = importerNotificationId,
            });
        }

        /// <summary>
        /// Outputs captured by <see cref="CaseworkerProcessesImporterNotificationEvent"/>.
        /// </summary>
        public class Info
        {
            /// <summary>
            /// Gets or sets the Importer Notification ID.
            /// </summary>
            public Guid ImporterNotificationId { get; set; }
        }

        /// <summary>
        /// A builder for <see cref="CaseworkerProcessesImporterNotificationEvent"/>.
        /// </summary>
        /// <param name="eventFactory">The event factory.</param>
        /// <param name="eventId">The event ID.</param>
        /// <param name="constructorArgs">The constructor args.</param>
        public class Builder(EventFactory eventFactory, string eventId, object[] constructorArgs = null)
            : Builder<CaseworkerProcessesImporterNotificationEvent>(eventFactory, eventId, constructorArgs)
        {
            // Field name/type must match CaseworkerProcessesImporterNotificationEvent.nonComplianceType exactly - the base builder copies it across by name.
            private defraimp_noncompliancetypenotification? nonComplianceType;

            /// <summary>
            /// Marks the Importer Notification as non-compliant with the given type.
            /// </summary>
            /// <param name="type">The non-compliance type.</param>
            /// <returns>The builder.</returns>
            public Builder WithNonComplianceType(defraimp_noncompliancetypenotification type)
            {
                this.nonComplianceType = type;

                return this;
            }
        }
    }
}
