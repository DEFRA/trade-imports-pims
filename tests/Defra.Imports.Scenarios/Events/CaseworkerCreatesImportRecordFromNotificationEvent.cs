namespace Defra.Imports.Scenarios.Events
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Defra.Imports.Scenarios.Extensions;
    using Microsoft.Extensions.Logging;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using ScenarioBuilder;

    /// <summary>
    /// An event for a caseworker creating an Import Record from an Importer Notification, as they do from the
    /// Importer Notification form. Requires an Importer Notification to have been submitted by an earlier event.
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
            var notification = context.Get<LogicAppSubmitsImporterNotificationEvent.Info>(nameof(LogicAppSubmitsImporterNotificationEvent));
            var importerNotificationId = notification.ImporterNotificationId;

            this.logger.LogInformation("Creating an Import Record from Importer Notification {ImporterNotificationId}.", importerNotificationId);

            var user = this.environment?.UserContext;
            var client = user != null && user.Personas.Contains(Persona.Caseworker)
                ? this.clientFactory.GetClient(user.Id)
                : await this.clientFactory.GetClientAsync(Persona.Caseworker);

            await client.ExecuteAsync(new defraimp_CreateImportRecordFromNotificationRequest
            {
                Target = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, importerNotificationId),
            });

            // The action does not return the new record, so find it through its link to the notification. The record
            // is created by a process that can complete after the action returns, hence the retry.
            Entity importRecord = null;

            await RetryExtensions.RetryUntilSucceedsAsync(
                async () =>
                {
                    var query = new QueryExpression(defraimp_importapplication.EntityLogicalName)
                    {
                        ColumnSet = new ColumnSet("defraimp_name"),
                        TopCount = 1,
                    };
                    query.Criteria.AddCondition("defraimp_primaryimporternotificationid", ConditionOperator.Equal, importerNotificationId);

                    var result = await client.RetrieveMultipleAsync(query);
                    importRecord = result.Entities.FirstOrDefault()
                        ?? throw new InvalidOperationException($"No Import Record has been created for Importer Notification {importerNotificationId} yet.");
                },
                this.logger);

            var importRecordName = importRecord.GetAttributeValue<string>("defraimp_name");

            this.logger.LogInformation("Created Import Record {ImportRecordId} ({ImportRecordName}).", importRecord.Id, importRecordName);

            context.Set(nameof(CaseworkerCreatesImportRecordFromNotificationEvent), new Info { ImportRecordId = importRecord.Id, ImportRecordName = importRecordName, ImporterNotificationId = importerNotificationId });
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

            /// <summary>
            /// Gets or sets the name of the created Import Record, as shown when it is selected in a lookup.
            /// </summary>
            public string ImportRecordName { get; set; }

            /// <summary>
            /// Gets or sets the ID of the Importer Notification that the Import Record was created from.
            /// </summary>
            public Guid ImporterNotificationId { get; set; }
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
