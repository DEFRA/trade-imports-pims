namespace Defra.Imports.Scenarios.Events
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Defra.Imports.Model;
    using Defra.Imports.Scenarios.Fakers;
    using Microsoft.Extensions.Logging;
    using Microsoft.Xrm.Sdk;
    using ScenarioBuilder;

    /// <summary>
    /// An event for the EU Imports Notifications Logic App submitting a new Importer Notification, as it does when it
    /// processes an IPAFFS notification message received on the Service Bus queue.
    /// </summary>
    /// <param name="eventId">The event ID.</param>
    /// <param name="clientFactory">The service client factory.</param>
    /// <param name="logger">The logger.</param>
    public class LogicAppSubmitsImporterNotificationEvent(string eventId, ServiceClientFactory clientFactory, ILogger<LogicAppSubmitsImporterNotificationEvent> logger)
        : Event(eventId)
    {
        private readonly ServiceClientFactory clientFactory = clientFactory;
        private readonly ILogger<LogicAppSubmitsImporterNotificationEvent> logger = logger;
        private ImporterNotificationFaker importerNotificationFaker;
        private bool withHealthCertificate;

        private ImporterNotificationFaker ImporterNotificationFaker
        {
            get
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();

                return this.importerNotificationFaker;
            }
        }

        /// <inheritdoc/>
        public override async Task ExecuteAsync(ScenarioContext context)
        {
            this.logger.LogInformation("Submitting an Importer Notification.");

            var importerNotification = this.ImporterNotificationFaker.Generate();

            // Not disposed here: GetClientAsync returns a client owned and cached by the factory for the
            // scenario's lifetime, released when the factory itself is disposed at the end of the scenario.
            var client = await this.clientFactory.GetClientAsync(Persona.LogicApp);
            var importerNotificationId = await client.CreateAsync(importerNotification);
            importerNotification.Id = importerNotificationId;

            this.logger.LogInformation("Created Importer Notification {ImporterNotificationId}.", importerNotificationId);

            // Created after the notification, not deep inserted: the document's workflow updates the parent, which must already exist.
            if (this.withHealthCertificate)
            {
                var healthCertificate = new IpaffsDocumentFaker()
                    .RuleFor(d => d.defraimp_DocumentType, f => defraimp_ipaffsdocument_defraimp_documenttype.Healthcertificate)
                    .RuleFor(d => d.defraimp_ImporterNotificationId, f => new EntityReference(defraimp_ImporterNotification.EntityLogicalName, importerNotificationId))
                    .Generate();

                await client.CreateAsync(healthCertificate);
            }

            context.Set(nameof(LogicAppSubmitsImporterNotificationEvent), new Info { ImporterNotificationId = importerNotificationId, ImporterNotification = importerNotification });
        }

        /// <summary>
        /// The outputs captured by the <see cref="LogicAppSubmitsImporterNotificationEvent"/> event.
        /// </summary>
        public class Info
        {
            /// <summary>
            /// Gets or sets the ID of the created Importer Notification.
            /// </summary>
            public Guid ImporterNotificationId { get; set; }

            /// <summary>
            /// Gets or sets the created Importer Notification, as generated and submitted by this event (not re-retrieved from Dataverse).
            /// </summary>
            public defraimp_ImporterNotification ImporterNotification { get; set; }
        }

        /// <summary>
        /// A builder for the <see cref="LogicAppSubmitsImporterNotificationEvent"/> event.
        /// </summary>
        /// <param name="eventFactory">The event factory.</param>
        /// <param name="eventId">The event ID.</param>
        /// <param name="constructorArgs">The constructor args.</param>
        public class Builder(EventFactory eventFactory, string eventId, object[] constructorArgs = null)
            : Builder<LogicAppSubmitsImporterNotificationEvent>(eventFactory, eventId, constructorArgs)
        {
            // Statuses per notification-schema.json's EconomicOperator.status definition.
            private static readonly string[] ConsignorStatuses = { "approved", "nonapproved", "suspended" };

            // Field name/type must match LogicAppSubmitsImporterNotificationEvent.importerNotificationFaker exactly - the base builder copies it across by name.
            private ImporterNotificationFaker importerNotificationFaker;
            private bool withHealthCertificate;

            /// <summary>
            /// Overrides the faker used to generate the Importer Notification.
            /// </summary>
            /// <param name="importerNotificationFaker">The faker to use.</param>
            /// <returns>The builder.</returns>
            public Builder WithImporterNotification(ImporterNotificationFaker importerNotificationFaker)
            {
                this.importerNotificationFaker = importerNotificationFaker;

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have the given type.
            /// </summary>
            /// <param name="type">The type.</param>
            /// <returns>The builder.</returns>
            public Builder WithType(defraimp_importernotificationtype type)
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();
                this.importerNotificationFaker.RuleFor(n => n.defraimp_type, f => type);

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have the given status.
            /// </summary>
            /// <param name="status">The status.</param>
            /// <returns>The builder.</returns>
            public Builder WithStatus(defraimp_importernotificationstatus status)
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();
                this.importerNotificationFaker.RuleFor(n => n.defraimp_status, f => status);

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have the given PIMS status.
            /// </summary>
            /// <param name="pimsStatus">The PIMS status.</param>
            /// <returns>The builder.</returns>
            public Builder WithPimsStatus(defraimp_pimsstatus pimsStatus)
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();
                this.importerNotificationFaker.RuleFor(n => n.defraimp_PIMSStatus, f => pimsStatus);

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have the given purpose of consignment.
            /// </summary>
            /// <param name="purposeOfConsignment">The display value of the purpose of consignment.</param>
            /// <returns>The builder.</returns>
            public Builder WithPurposeOfConsignment(defraimp_purposeofconsignment purposeOfConsignment)
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();

                this.importerNotificationFaker.RuleFor(n => n.defraimp_PurposeofConsignment, f => purposeOfConsignment);

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have the given non-compliance type.
            /// </summary>
            /// <param name="type">The non-compliance type.</param>
            /// <returns>The builder.</returns>
            public Builder WithNotificationNonComplianceType(defraimp_noncompliancetypenotification type)
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();
                this.importerNotificationFaker.RuleFor(n => n.defraimp_TypeofNonCompliance, _ => type);

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification's non-compliance details.
            /// </summary>
            /// <param name="type">The non-compliance type.</param>
            /// <param name="otherComments">Optional comments for the Other type.</param>
            /// <returns>The builder.</returns>
            public Builder WithNotificationNonCompliance(
                defraimp_noncompliancetypenotification type,
                string otherComments = null)
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();

                this.importerNotificationFaker.RuleFor(n => n.defraimp_TypeofNonCompliance, _ => type);

                if (type == defraimp_noncompliancetypenotification.Other)
                {
                    this.importerNotificationFaker.RuleFor(n => n.defraimp_NonComplianceOtherComments, f => otherComments ?? f.Lorem.Sentence());
                }

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification as importing from a charity, populating the Charity tab's consignor two fields.
            /// </summary>
            /// <returns>The builder.</returns>
            public Builder WithImportingFromCharity()
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();
                this.importerNotificationFaker.RuleFor(n => n.defraimp_importingfromcharity, f => true);

                // The Charity tab is bound to the "consignor two" fields (see Charity_Tab in the Importer Notification FormXml).
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwotype, f => "charity");
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwostatus, f => f.PickRandom(ConsignorStatuses));
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoindividualname, f => f.Name.FullName());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwocompanyname, f => f.Company.CompanyName());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddressemail, f => f.Internet.Email());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddresstelephone, f => f.Phone.PhoneNumber());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddressuktelephone, f => f.Random.ReplaceNumbers("###########"));
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwointernationalphonecode, f => f.Random.ReplaceNumbers("##"));
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwointernationalphonenumber, f => f.Random.ReplaceNumbers("##########"));
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddressaddressline1, f => f.Address.StreetAddress());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddressaddressline2, f => f.Address.SecondaryAddress());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddressaddressline3, f => f.Address.County());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddresscity, f => f.Address.City());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoaddresspostalzipcode, f => f.Address.ZipCode());
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwoapprovalnumber, f => f.Random.Replace("APP-#####"));
                this.importerNotificationFaker.RuleFor(n => n.defraimp_consignortwootheridentifier, f => f.Random.Replace("ID-#####"));

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have a Health Certificate document with a URL.
            /// </summary>
            /// <returns>The builder.</returns>
            public Builder WithHealthCertificate()
            {
                this.withHealthCertificate = true;

                return this;
            }

            /// <summary>
            /// Configures the Importer Notification to have one permanent address record.
            /// </summary>
            /// <returns>The builder.</returns>
            public Builder WithPermanentAddress()
            {
                this.importerNotificationFaker ??= new ImporterNotificationFaker();
                this.importerNotificationFaker.RuleFor(
                    n => n.defraimp_defraimp_importernotification_defraimp_notificationpermanentaddress_ImporterNotificationId,
                    f => new NotificationPermanentAddressFaker().Generate(1));

                return this;
            }
        }
    }
}
