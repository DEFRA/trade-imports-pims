namespace Defra.Imports.Application.ImporterNotifications
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Defra.Imports.Application.ImporterNotifications.Messages;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.Infrastructure.Logging;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Creates or updates an importer notification and its commodity complements from a service bus message. A message
    /// is processed only if its schema version is the current one. The writes are explicit: a single <c>Create</c> of
    /// a new notification, which carries its complements, or an <c>Update</c> of an existing one followed by its
    /// complements.
    /// </summary>
    public sealed class ImporterNotificationUpserter : IImporterNotificationUpserter
    {
        // The legacy processor traced under the name of its class, so the trace output keeps that name.
        private const string LogTag = "ProcessINSASBMessage";

        // The schema names of the environment variables that the upsert reads.
        private const string SchemaVersionVariable = "defraimp_INSVersionNumber";
        private const string EuImportsTeamVariable = "defraimp_EUImportsTeam";

        private readonly IOrganizationService service;
        private readonly ImporterNotificationMessageQueries queries;
        private readonly EnvironmentVariableQueries environmentVariables;
        private readonly ImporterNotificationComplementWriter complements;
        private readonly ILogWriter logger;

        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationUpserter"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, which creates and updates the notification.</param>
        /// <param name="queries">The queries that find the notification, the countries and the team.</param>
        /// <param name="environmentVariables">The reader of the environment variables.</param>
        /// <param name="complements">The writer of the commodity complements.</param>
        /// <param name="logger">The log writer.</param>
        public ImporterNotificationUpserter(
            IOrganizationService service,
            ImporterNotificationMessageQueries queries,
            EnvironmentVariableQueries environmentVariables,
            ImporterNotificationComplementWriter complements,
            ILogWriter logger)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
            this.environmentVariables = environmentVariables ?? throw new ArgumentNullException(nameof(environmentVariables));
            this.complements = complements ?? throw new ArgumentNullException(nameof(complements));
            this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <inheritdoc/>
        public ImporterNotificationUpsertResult Upsert(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                var errorMessage = "Error processing Importer Notification - service bus message is null or empty";
                this.logger.Log(Severity.Error, LogTag, errorMessage);
                return Error(errorMessage);
            }

            if (!this.TryDeserializeMessage(message, out var insObject, out var deserializeError))
            {
                return Error(deserializeError);
            }

            if (string.IsNullOrWhiteSpace(insObject?.Data?.ExchangedDocument?.Identifier))
            {
                var errorMessage = "Error processing Importer Notification - message does not contain data.exchangedDocument.identifier";
                this.logger.Log(Severity.Error, LogTag, errorMessage);
                return Error(errorMessage);
            }

            if (!this.IsSchemaVersionCurrent(insObject))
            {
                var infoMessage = $"Not processing Importer Notification - message schema version '{insObject.Metadata?.SchemaVersion}' does not match current schema version.";
                this.logger.Log(Severity.Info, LogTag, infoMessage);
                return new ImporterNotificationUpsertResult(false, "version", infoMessage);
            }

            try
            {
                var existingNotification = this.queries.FindByName(insObject.Data.ExchangedDocument.Identifier);

                return existingNotification != null
                    ? this.TryUpdateExisting(existingNotification, insObject)
                    : this.TryCreateNew(insObject);
            }
            catch (Exception ex)
            {
                var errorMessage = $"Error processing Importer Notification: {ex.Message}";
                this.logger.Log(Severity.Error, LogTag, errorMessage);
                return Error(errorMessage);
            }
        }

        private static ImporterNotificationUpsertResult Error(string message)
        {
            return new ImporterNotificationUpsertResult(false, "error", message);
        }

        private static HashSet<string> CollectCountryCodes(INSObject insObject)
        {
            var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            AddIfNotBlank(codes, insObject.Data?.ExchangedDocument?.Issuer?.PostalAddress?.CountryId);

            var consignment = insObject.Data?.SpecifiedConsignment;
            if (consignment != null)
            {
                AddIfNotBlank(codes, consignment.OriginCountry?.Code?.Value);
                AddIfNotBlank(codes, consignment.ConsigneeParty?.PostalAddress?.CountryId);
                AddIfNotBlank(codes, consignment.Importer?.PostalAddress?.CountryId);
                AddIfNotBlank(codes, consignment.ConsignorParty?.PostalAddress?.CountryId);
                AddIfNotBlank(codes, consignment.DespatchParty?.PostalAddress?.CountryId);
                AddIfNotBlank(codes, consignment.DeliveryParty?.PostalAddress?.CountryId);
                AddIfNotBlank(codes, consignment.Carrier?.PostalAddress?.CountryId);
            }

            return codes;
        }

        private static void AddIfNotBlank(HashSet<string> set, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                set.Add(value);
            }
        }

        private ImporterNotificationUpsertResult TryUpdateExisting(defraimp_ImporterNotification existing, INSObject insObject)
        {
            var identifier = insObject.Data.ExchangedDocument.Identifier;

            if (existing.defraimp_AggregateVersion < insObject.AggregateVersion)
            {
                this.Populate(existing, insObject, true);
                this.service.Update(existing);
                this.complements.DeleteExisting(existing);
                this.complements.Create(existing.ToEntityReference(), insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem);

                var successMessage = $"Importer Notification with Name: {identifier} updated successfully.";
                this.logger.Log(Severity.Info, LogTag, successMessage);
                return new ImporterNotificationUpsertResult(true, "success", successMessage);
            }

            if (!existing.defraimp_AggregateVersion.HasValue)
            {
                return this.TryUpdateByLastUpdatedDate(existing, insObject);
            }

            var infoMessage = $"No update needed for Importer Notification with Name: {identifier}. Existing version: {existing.defraimp_AggregateVersion}, Incoming version: {insObject.AggregateVersion}";
            this.logger.Log(Severity.Info, LogTag, infoMessage);
            return new ImporterNotificationUpsertResult(false, "noUpdate", infoMessage);
        }

        private ImporterNotificationUpsertResult TryUpdateByLastUpdatedDate(defraimp_ImporterNotification existing, INSObject insObject)
        {
            var identifier = insObject.Data.ExchangedDocument.Identifier;

            // TODO: the status changes are ordered by their date text rather than as dates, so day-first dates can sort
            // wrongly. This should be investigated, but is preserved by the refactoring.
            var lastStatusChange = insObject.StatusChanges != null && insObject.StatusChanges.Length > 0
                ? insObject.StatusChanges.OrderByDescending(sc => sc.DateChanged).FirstOrDefault()
                : null;

            if (lastStatusChange == null)
            {
                var infoMessage = $"No update needed for Importer Notification with Name: {identifier}. Existing record is up to date (no status change found).";
                this.logger.Log(Severity.Info, LogTag, infoMessage);
                return new ImporterNotificationUpsertResult(false, "noUpdate", infoMessage);
            }

            var cultureInfo = new CultureInfo("en-GB");
            DateTime.TryParse(lastStatusChange.DateChanged, cultureInfo, DateTimeStyles.None, out var updatedDate);

            // TODO: when the existing notification has no last updated date this comparison is always false, so such a
            // record is never updated by date. This should be investigated, but is preserved by the refactoring.
            if (updatedDate > existing.defraimp_lastupdated)
            {
                this.Populate(existing, insObject, true);
                this.service.Update(existing);
                this.complements.DeleteExisting(existing);
                this.complements.Create(existing.ToEntityReference(), insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem);

                var successMessage = $"Importer Notification with Name: {identifier} updated successfully based on last updated date.";
                this.logger.Log(Severity.Info, LogTag, successMessage);
                return new ImporterNotificationUpsertResult(true, "success", successMessage);
            }

            var noUpdateMessage = $"No update needed for Importer Notification with Name: {identifier}. Existing record is up to date based on last updated date.";
            this.logger.Log(Severity.Info, LogTag, noUpdateMessage);
            return new ImporterNotificationUpsertResult(false, "noUpdate", noUpdateMessage);
        }

        private ImporterNotificationUpsertResult TryCreateNew(INSObject insObject)
        {
            var identifier = insObject.Data.ExchangedDocument.Identifier;
            var newNotification = new defraimp_ImporterNotification();
            this.Populate(newNotification, insObject, false);

            if (newNotification.defraimp_status != defraimp_importernotificationstatus.Draft)
            {
                this.AssignEuImportsTeamOwner(newNotification);
                this.complements.Attach(newNotification, insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem);
                this.service.Create(newNotification);

                var successMessage = $"Importer Notification with Name: {identifier} created successfully.";
                this.logger.Log(Severity.Info, LogTag, successMessage);
                return new ImporterNotificationUpsertResult(true, "success", successMessage);
            }

            var draftMessage = $"Importer Notification with Name: {identifier} is in Draft status. Not creating record.";
            this.logger.Log(Severity.Info, LogTag, draftMessage);
            return new ImporterNotificationUpsertResult(false, "draft", draftMessage);
        }

        // The schema version of the message must be that of the environment variable. A variable with no value
        // matches no message, so nothing is processed until the version is configured.
        private bool IsSchemaVersionCurrent(INSObject insObject)
        {
            var currentVersion = this.environmentVariables.GetValue(SchemaVersionVariable);

            return !string.IsNullOrWhiteSpace(currentVersion)
                && string.Equals(currentVersion, insObject?.Metadata?.SchemaVersion, StringComparison.OrdinalIgnoreCase);
        }

        // A new notification is owned by the EU Imports team, if the environment variable holds the identifier of a
        // team that exists. Otherwise it is left with the owner that the platform gives it, the executing user.
        private void AssignEuImportsTeamOwner(defraimp_ImporterNotification importerNotification)
        {
            if (!Guid.TryParse(this.environmentVariables.GetValue(EuImportsTeamVariable), out var teamId))
            {
                return;
            }

            var team = this.queries.FindTeam(teamId);
            if (team != null)
            {
                importerNotification.OwnerId = team.ToEntityReference();
            }
        }

        // The countries are read first, before any field is set, as the legacy processor read them.
        private void Populate(defraimp_ImporterNotification importerNotification, INSObject insObject, bool isUpdate)
        {
            var countries = this.GetCountries(insObject);
            ImporterNotificationPopulator.Populate(importerNotification, insObject, isUpdate, countries);
        }

        private Dictionary<string, defra_country> GetCountries(INSObject insObject)
        {
            var countryCodes = CollectCountryCodes(insObject);
            var dictionary = new Dictionary<string, defra_country>(StringComparer.OrdinalIgnoreCase);

            if (countryCodes.Count == 0)
            {
                return dictionary;
            }

            foreach (var country in this.queries.FindCountriesByIsoCodes(countryCodes))
            {
                if (!string.IsNullOrWhiteSpace(country.defra_isocodealpha2))
                {
                    dictionary[country.defra_isocodealpha2] = country;
                }
            }

            foreach (var code in countryCodes)
            {
                if (!dictionary.ContainsKey(code))
                {
                    this.logger.Log(Severity.Warning, LogTag, $"Country with ISO code '{code}' not found in Dataverse.");
                }
            }

            return dictionary;
        }

        private bool TryDeserializeMessage(string message, out INSObject insObject, out string errorMessage)
        {
            try
            {
                insObject = InsMessageSerializer.Deserialize<INSObject>(message);
                errorMessage = null;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Error deserializing message: {ex.Message}";
                this.logger.Log(Severity.Error, LogTag, errorMessage);
                insObject = null;
                return false;
            }
        }
    }
}
