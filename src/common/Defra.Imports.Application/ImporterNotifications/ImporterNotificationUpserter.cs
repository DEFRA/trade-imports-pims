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
    /// Creates or updates an importer notification and its commodity complements from a service bus message. The
    /// writes are explicit: <c>Create</c> or <c>Update</c> of the notification, then the complements.
    /// </summary>
    public sealed class ImporterNotificationUpserter : IImporterNotificationUpserter
    {
        // The legacy processor traced under the name of its class, so the trace output keeps that name.
        private const string LogTag = "ProcessINSASBMessage";

        private readonly IOrganizationService service;
        private readonly ImporterNotificationMessageQueries queries;
        private readonly ImporterNotificationComplementWriter complements;
        private readonly ILogWriter logger;

        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationUpserter"/> class.</summary>
        /// <param name="service">The current invocation's organisation service, which creates and updates the notification.</param>
        /// <param name="queries">The queries that find the notification and the countries.</param>
        /// <param name="complements">The writer of the commodity complements.</param>
        /// <param name="logger">The log writer.</param>
        public ImporterNotificationUpserter(
            IOrganizationService service,
            ImporterNotificationMessageQueries queries,
            ImporterNotificationComplementWriter complements,
            ILogWriter logger)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.queries = queries ?? throw new ArgumentNullException(nameof(queries));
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
                this.complements.Create(existing, insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem);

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
                this.complements.Create(existing, insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem);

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
                var importerNotificationId = this.service.Create(newNotification);
                newNotification.Id = importerNotificationId;

                this.complements.Create(newNotification, insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem);

                var successMessage = $"Importer Notification with Name: {identifier} created successfully.";
                this.logger.Log(Severity.Info, LogTag, successMessage);
                return new ImporterNotificationUpsertResult(true, "success", successMessage);
            }

            var draftMessage = $"Importer Notification with Name: {identifier} is in Draft status. Not creating record.";
            this.logger.Log(Severity.Info, LogTag, draftMessage);
            return new ImporterNotificationUpsertResult(false, "draft", draftMessage);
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
