namespace Defra.Imports.Scenarios.Events
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Defra.Imports.Scenarios.Extensions;
    using Microsoft.Extensions.Logging;
    using Microsoft.Xrm.Sdk;
    using ScenarioBuilder;

    /// <summary>
    /// An event for a caseworker creating an Import Record from an Importer Notification.
    /// </summary>
    /// <param name="eventId">The event ID.</param>
    /// <param name="clientFactory">The service client factory.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="environment">The scenario environment, used to act as the logged-in caseworker when there is one.</param>
    public class CaseworkerCreatesImportRecordFromNotificationEvent(string eventId, ServiceClientFactory clientFactory, ILogger<CaseworkerCreatesImportRecordFromNotificationEvent> logger, ScenarioEnvironmentContext environment = null)
        : Event(eventId)
    {
        private readonly ServiceClientFactory clientFactory = clientFactory;
        private readonly ILogger<CaseworkerCreatesImportRecordFromNotificationEvent> logger = logger;
        private readonly ScenarioEnvironmentContext environment = environment;

        /// <inheritdoc/>
        public override async Task ExecuteAsync(ScenarioContext context)
        {
            var importerNotificationId = context.Get<LogicAppSubmitsImporterNotificationEvent.Info>(nameof(LogicAppSubmitsImporterNotificationEvent)).ImporterNotificationId;

            this.logger.LogInformation("Creating an Import Record from Importer Notification {ImporterNotificationId}.", importerNotificationId);

            var user = this.environment?.UserContext;
            var client = user != null && user.Personas.Contains(Persona.Caseworker)
                ? this.clientFactory.GetClient(user.Id)
                : await this.clientFactory.GetClientAsync(Persona.Caseworker);

            await client.ExecuteAsync(new defraimp_CreateImportRecordFromNotificationRequest
            {
                Target = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, importerNotificationId),
            });

            var importRecordId = await client.RetrieveImportRecordCreatedFromNotificationAsync(importerNotificationId, this.logger);

            this.logger.LogInformation("Created Import Record {ImportRecordId}.", importRecordId);

            context.Set(nameof(CaseworkerCreatesImportRecordFromNotificationEvent), new Info { ImportRecordId = importRecordId });
        }

        /// <summary>
        /// The outputs captured by the <see cref="CaseworkerCreatesImportRecordFromNotificationEvent"/> event.
        /// </summary>
        public class Info
        {
            /// <summary>
            /// Gets or sets the ID of the created Import Record.
            /// </summary>
            public Guid ImportRecordId { get; set; }
        }

        /// <summary>
        /// A builder for the <see cref="CaseworkerCreatesImportRecordFromNotificationEvent"/> event.
        /// </summary>
        /// <param name="eventFactory">The event factory.</param>
        /// <param name="eventId">The event ID.</param>
        /// <param name="constructorArgs">The constructor args.</param>
        public class Builder(EventFactory eventFactory, string eventId, object[] constructorArgs = null)
            : Builder<CaseworkerCreatesImportRecordFromNotificationEvent>(eventFactory, eventId, constructorArgs)
        {
        }
    }
}
