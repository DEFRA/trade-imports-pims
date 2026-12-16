namespace Defra.Imports.BusinessLogic.ImporterNotification
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Defra.Imports.BusinessLogic.Extensions;
    using Defra.Imports.BusinessLogic.ImporterNotification.JsonFormatterClassObjects.INSObject;
    using Defra.Imports.BusinessLogic.Logging;
    using Defra.Imports.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Class to handle the create or update of the importer notification and related records based on input.
    /// </summary>
    public class ProcessINSASBMessage
    {
        private readonly IOrganizationService orgSvc;
        private readonly ILogWriter logger;

        private readonly string euImportsTeam = "defraimp_EUImportsTeam";

        private readonly string insVersion = "defraimp_INSVersionNumber";

        /// <summary>
        /// Initializes a new instance of the <see cref="ProcessINSASBMessage"/> class.
        /// </summary>
        /// <param name="orgSvc">Org service.</param>
        /// <param name="logger">Logger.</param>
        public ProcessINSASBMessage(IOrganizationService orgSvc, ILogWriter logger)
        {
            this.orgSvc = orgSvc;
            this.logger = logger;
        }

        /// <summary>
        /// Method to process the service bus message.
        /// </summary>
        /// <param name="message">Service bus message.</param>
        /// <returns>Returns a tuple with success status (bool) and response message (string).</returns>
        public Tuple<bool, string, string> UpsertImporterNotification(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                var errorMessage = "Error processing Importer Notification - service bus message is null or empty";
                this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                return Tuple.Create(false, "error", errorMessage);
            }

            if (!this.TryDeserializeMessage(message, out var insObject, out var deserializeError))
            {
                return Tuple.Create(false, "error", deserializeError);
            }

            if (string.IsNullOrWhiteSpace(insObject?.Data?.ExchangedDocument?.Identifier))
            {
                var errorMessage = "Error processing Importer Notification - message does not contain data.exchangedDocument.identifier";
                this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                return Tuple.Create(false, "error", errorMessage);
            }

            if (!this.IsSchemaVersionCurrent(insObject))
            {
                var infoMessage = $"Not processing Importer Notification - message schema version '{insObject.Metadata?.SchemaVersion}' does not match current schema version.";
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), infoMessage);
                return Tuple.Create(false, "version", infoMessage);
            }

            try
            {
                var countries = this.GetCountriesFromInsObject(insObject);

                var existingNotification = this.FindExistingNotification(insObject.Data.ExchangedDocument.Identifier);

                return existingNotification != null
                    ? this.TryUpdateExisting(existingNotification, insObject, countries)
                    : this.TryCreateNew(insObject, countries);
            }
            catch (Exception ex)
            {
                var errorMessage = $"Error processing Importer Notification: {ex}";
                this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                throw new InvalidPluginExecutionException($"Error processing Importer Notification: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Populates the importer notification fields based on the INSObject data.
        /// </summary>
        /// <param name="importerNotification">Importer notification to populate.</param>
        /// <param name="insObject">Data object to populate from.</param>
        /// <param name="isUpdate">Indicates whether the operation is an update.</param>
        /// <returns>The populated importer notification entity.</returns>
        public defraimp_ImporterNotification PopulateImporterNotificationFields(defraimp_ImporterNotification importerNotification, INSObject insObject, bool isUpdate, Dictionary<string, defra_country> countries)
        {
            importerNotification.defraimp_AggregateVersion = insObject.AggregateVersion;
            importerNotification.defraimp_type = this.ResolveNotificationType(insObject.Data?.Type);

            this.ApplySubmissionDetails(importerNotification, insObject);

            if (isUpdate)
            {
                this.ApplyLastUpdatedDetails(importerNotification, insObject);
            }

            if (insObject.Data?.ExchangedDocument != null)
            {
                importerNotification = this.PopulateExchangedDocumentInformation(importerNotification, insObject, isUpdate, countries);
            }

            if (insObject.Data?.SpecifiedConsignment != null)
            {
                importerNotification = this.PopulateConsignmentDetails(importerNotification, insObject, countries);
            }

            return importerNotification;
        }

        /// <summary>
        /// Populating the exchanged document information from the INSObject into the importer notification entity.
        /// </summary>
        /// <param name="importerNotification">Importer notification to be updated.</param>
        /// <param name="insObject">INS object with the information to update.</param>
        /// <param name="isUpdate">Is the importer notification being updated or created.</param>
        /// <param name="countries">Dictionary of country codes to defra_country entities.</param>
        /// <returns>Updated importer notification entity.</returns>
        public defraimp_ImporterNotification PopulateExchangedDocumentInformation(defraimp_ImporterNotification importerNotification, INSObject insObject, bool isUpdate, Dictionary<string, defra_country> countries)
        {
            var document = insObject.Data.ExchangedDocument;

            importerNotification.defraimp_Name = document.Identifier;
            importerNotification.defraimp_TraderReference = document.TraderAssignedId;
            importerNotification.defraimp_Version = document.VersionId;
            importerNotification.defraimp_status = this.ResolveNotificationStatus(document.NotificationStatusCode);

            this.ApplyIssuerDetails(importerNotification, document.Issuer, countries);

            return importerNotification;
        }

        /// <summary>
        /// Populate Consignment level information from the INSObject into the importer notification entity.
        /// </summary>
        /// <param name="importerNotification">Importer notification to be populated.</param>
        /// <param name="insObject">INSObject containing consignment details.</param>
        /// <param name="countries">Dictionary of country codes to defra_country entities.</param>
        /// <returns>Populated importer notification entity.</returns>
        public defraimp_ImporterNotification PopulateConsignmentDetails(defraimp_ImporterNotification importerNotification, INSObject insObject, Dictionary<string, defra_country> countries)
        {
            var consignment = insObject.Data.SpecifiedConsignment;

            this.ApplyOriginDetails(importerNotification, consignment, countries);
            this.ApplyConsigneeDetails(importerNotification, consignment.ConsigneeParty, countries);
            this.ApplyImporterDetails(importerNotification, consignment.Importer, countries);
            this.ApplyConsignorDetails(importerNotification, consignment.ConsignorParty, countries);
            this.ApplyPlaceOfOriginDetails(importerNotification, consignment.DespatchParty, countries);
            this.ApplyPlaceOfDestinationDetails(importerNotification, consignment, countries);
            this.ApplyTransporterDetails(importerNotification, consignment.Carrier, countries);
            this.ApplyTransportMovementDetails(importerNotification, consignment);

            if (consignment.FinalDestinationLocation != null)
            {
                importerNotification.defraimp_cphnumber = consignment.FinalDestinationLocation.Identifier;
            }

            if (consignment.UnloadingBaseportLocation != null)
            {
                importerNotification.defraimp_portofentry = consignment.UnloadingBaseportLocation.Identifier;
            }

            return importerNotification;
        }

        /// <summary>
        /// Formats an address into a single line string.
        /// </summary>
        /// <param name="line1">Address line 1.</param>
        /// <param name="line2">Address line 2.</param>
        /// <param name="city">City name.</param>
        /// <param name="postcode">Postcode.</param>
        /// <returns>Formatted address string.</returns>
        public string FormatAddress(string line1, string line2, string city, string postcode)
        {
            var parts = new List<string>();

            if (!string.IsNullOrWhiteSpace(line1))
            {
                parts.Add(line1);
            }

            if (!string.IsNullOrWhiteSpace(line2))
            {
                parts.Add(line2);
            }

            if (!string.IsNullOrWhiteSpace(city))
            {
                parts.Add(city);
            }

            if (!string.IsNullOrWhiteSpace(postcode))
            {
                parts.Add(postcode);
            }

            return string.Join(", ", parts);
        }

        /// <summary>
        /// Compares two postal addresses to determine if they are the same.
        /// </summary>
        /// <param name="address1">First postal address.</param>
        /// <param name="address2">Second postal address.</param>
        /// <returns>True if addresses match, false otherwise.</returns>
        public bool IsSameAddress(PostalAddress address1, PostalAddress address2)
        {
            if (address1 == null && address2 == null)
            {
                return true;
            }

            if (address1 == null || address2 == null)
            {
                return false;
            }

            return string.Equals(address1.LineOne, address2.LineOne, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.LineTwo, address2.LineTwo, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.CityName, address2.CityName, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.PostcodeCode, address2.PostcodeCode, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(address1.CountryId, address2.CountryId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retrieves country records from Dataverse based on country codes in the INSObject.
        /// </summary>
        /// <param name="insObject">The INS object containing country codes.</param>
        /// <returns>Dictionary of country code to defra_country entity.</returns>
        public Dictionary<string, defra_country> GetCountriesFromInsObject(INSObject insObject)
        {
            var countryCodes = this.CollectCountryCodesFromInsObject(insObject);

            if (countryCodes.Count == 0)
            {
                return new Dictionary<string, defra_country>(StringComparer.OrdinalIgnoreCase);
            }

            var query = this.BuildCountryQuery(countryCodes);
            var results = this.orgSvc.RetrieveMultiple(query);

            return this.BuildCountryDictionary(countryCodes, results);
        }

        /// <summary>
        /// Checks whether the schema version of the supplied INSObject matches the current value of the
        /// "defraimp_INSVersionNumber" environment variable.
        /// </summary>
        /// <param name="insObject">INS object containing the schema version to validate.</param>
        /// <returns>True if the schema version matches the environment variable value; otherwise false.</returns>
        public bool IsSchemaVersionCurrent(INSObject insObject)
        {
            var insVersionNumber = this.GetEnvironmentVariableValue(this.insVersion);

            if (string.IsNullOrWhiteSpace(insVersionNumber))
            {
                return false;
            }

            return string.Equals(insVersionNumber, insObject?.Metadata?.SchemaVersion, StringComparison.OrdinalIgnoreCase);
        }

        private static StatusChange GetStatusChange(INSObject insObject, Func<StatusChange, bool> predicate, bool ascending)
        {
            if (insObject.StatusChanges == null || insObject.StatusChanges.Length == 0)
            {
                return null;
            }

            var ordered = ascending
                ? insObject.StatusChanges.OrderBy(sc => sc.DateChanged)
                : insObject.StatusChanges.OrderByDescending(sc => sc.DateChanged);

            return ordered.FirstOrDefault(predicate);
        }

        private int? GetNumberOfAnimals(IncludedTradeLineItem lineItem)
        {
            var numberOfAnimals = lineItem.SpecifiedLineTradeDelivery != null && lineItem.SpecifiedLineTradeDelivery.Length > 0
                ? lineItem.SpecifiedLineTradeDelivery[0]?.ProductUnitQuantity?.Content
                : null;
            if (numberOfAnimals == null)
            {
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), "No number of animals identified");
            }

            return numberOfAnimals;
        }

        private string FormatNumberOfAnimals(int? numberOfAnimals)
        {
            var stringAnimals = numberOfAnimals.HasValue ? numberOfAnimals.Value.ToString(CultureInfo.InvariantCulture) : null;
            if (stringAnimals == null)
            {
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), "Could not format string number of animals");
            }

            return stringAnimals;
        }

        private int? GetNumberOfPackages(IncludedTradeLineItem lineItem)
        {
            var numberOfPackages = lineItem.PhysicalReferencedLogisticsPackage != null && lineItem.PhysicalReferencedLogisticsPackage.Length > 0
                ? lineItem.PhysicalReferencedLogisticsPackage[0]?.ItemQuantity
                : null;
            if (numberOfPackages == null)
            {
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), "Could not find value for number of packages");
            }

            return numberOfPackages;
        }

        private string GetCommodityId(IncludedTradeLineItem lineItem)
        {
            var commodityId = lineItem.ApplicableClassification?.Length > 0 ? lineItem.ApplicableClassification[0]?.ClassCode?.Value : null;
            if (commodityId == null)
            {
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), "Could not find commodity ID");
            }

            return commodityId;
        }

        private string GetCommodityDescription(IncludedTradeLineItem lineItem)
        {
            var description = lineItem.Description != null && lineItem.Description.Length > 0
                ? string.Join(", ", lineItem.Description)
                : null;
            if (description == null)
            {
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), "Could not find commodity description");
            }

            return description;
        }

        private defraimp_commoditycomplement BuildCommodityComplement(EntityReference importerNotification, IncludedTradeLineItem lineItem, bool isUpdate, Dictionary<string, defra_country> countries)
        {
            var commodityComplement = new defraimp_commoditycomplement
            {
                defraimp_ImporterNotificationId = isUpdate ? importerNotification : null,
                defraimp_NumberofAnimals = this.FormatNumberOfAnimals(this.GetNumberOfAnimals(lineItem)),
                defraimp_NumberofPackages = this.GetNumberOfPackages(lineItem),
                defraimp_name = lineItem.ScientificName,
                defraimp_commodityid = this.GetCommodityId(lineItem),
                defraimp_commoditydescription = this.GetCommodityDescription(lineItem),
                defraimp_speciesname = lineItem.ScientificName,
                defraimp_speciescommonname = lineItem.CommonName,
            };

            if (lineItem.IndividualTradeProductInstance != null)
            {
                var relatedAnimals = new EntityCollection();

                foreach (var instance in lineItem.IndividualTradeProductInstance)
                {
                    if (instance == null || (instance.PermanentLocation == null && (instance.Identifier == null || instance.Identifier.Length == 0)))
                    {
                        continue;
                    }

                    relatedAnimals.Entities.Add(this.BuildAnimal(instance, lineItem.ScientificName, importerNotification, countries));
                }

                if (relatedAnimals.Entities.Count > 0)
                {
                    var relationship = new Relationship(defraimp_animal.Fields.defraimp_animal_species_defraimp_commoditycomplement);
                    commodityComplement.RelatedEntities.Add(relationship, relatedAnimals);
                }
            }

            return commodityComplement;
        }

        private defraimp_animal BuildAnimal(IndividualTradeProductInstance instance, string commodityComplementName, EntityReference importerNotification, Dictionary<string, defra_country> countries)
        {
            try
            {
                var address = instance.PermanentLocation?.PostalAddress;
                var contact = instance.PermanentLocation?.DefinedContact?.FirstOrDefault();

                var animal = new defraimp_animal
                {
                    defraimp_Name = commodityComplementName,
                    defraimp_importernotification = importerNotification,
                    defraimp_addressline1 = address?.LineOne,
                    defraimp_addressline2 = address?.LineTwo,
                    defraimp_city = address?.CityName,
                    defraimp_county = address?.CountrySubDivisionName,
                    defraimp_postcode = address?.PostcodeCode,
                    defraimp_telephone = contact?.TelephoneUniversalCommunication,
                    defraimp_email = contact?.EmailURIUniversalCommunication,
                };

                if (!string.IsNullOrWhiteSpace(address?.CountryId) && countries != null && countries.TryGetValue(address.CountryId, out var country))
                {
                    animal.defraimp_country = country.ToEntityReference();
                }

                if (instance.Identifier != null)
                {
                    var relatedIdentifiers = new EntityCollection();

                    foreach (var productIdentifier in instance.Identifier)
                    {
                        if (productIdentifier == null)
                        {
                            continue;
                        }

                        relatedIdentifiers.Entities.Add(this.BuildIdentifier(animal, productIdentifier));
                    }

                    if (relatedIdentifiers.Entities.Count > 0)
                    {
                        var relationship = new Relationship(defraimp_animal.Fields.defraimp_identifier_animal_defraimp_animal);
                        animal.RelatedEntities.Add(relationship, relatedIdentifiers);
                    }
                }

                return animal;
            }
            catch (Exception ex)
            {
                var errorMessage = $"Error building animal for commodity '{commodityComplementName}': {ex.Message}";
                this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                throw new InvalidPluginExecutionException(errorMessage, ex);
            }
        }

        private defraimp_identifier BuildIdentifier(defraimp_animal animal, ProductIdentifier productIdentifier)
        {
            try
            {
                return new defraimp_identifier
                {
                    defraimp_Name = productIdentifier.TypeCode,
                    defraimp_value = productIdentifier.Content,
                };
            }
            catch (Exception ex)
            {
                var errorMessage = $"Error building identifier of type '{productIdentifier?.TypeCode}': {ex.Message}";
                this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                throw new InvalidPluginExecutionException(errorMessage, ex);
            }
        }

        private Tuple<bool, string, string> TryUpdateExisting(defraimp_ImporterNotification existing, INSObject insObject, Dictionary<string, defra_country> countries)
        {
            var identifier = insObject.Data.ExchangedDocument.Identifier;

            if (existing.defraimp_AggregateVersion < insObject.AggregateVersion)
            {
                this.PopulateImporterNotificationFields(existing, insObject, true, countries);

                try
                {
                    this.orgSvc.Update(existing);
                }
                catch (Exception ex)
                {
                    var errorMessage = $"Error updating Importer Notification with Name: {identifier}. Exception: {ex.Message}";
                    this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                    throw new InvalidPluginExecutionException(errorMessage, ex);
                }

                this.DeleteExistingConsignmentItems(existing);
                this.ApplyConsignmentItemDetails(existing.ToEntityReference(), insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem, countries);

                var successMessage = $"Importer Notification with Name: {identifier} updated successfully.";
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), successMessage);
                return Tuple.Create(true, "success", successMessage);
            }

            if (!existing.defraimp_AggregateVersion.HasValue)
            {
                return this.TryUpdateByLastUpdatedDate(existing, insObject, countries);
            }

            var infoMessage = $"No update needed for Importer Notification with Name: {identifier}. Existing version: {existing.defraimp_AggregateVersion}, Incoming version: {insObject.AggregateVersion}";
            this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), infoMessage);
            return Tuple.Create(false, "noUpdate", infoMessage);
        }

        private Tuple<bool, string, string> TryUpdateByLastUpdatedDate(defraimp_ImporterNotification existing, INSObject insObject, Dictionary<string, defra_country> countries)
        {
            var identifier = insObject.Data.ExchangedDocument.Identifier;
            var lastStatusChange = insObject.StatusChanges != null && insObject.StatusChanges.Length > 0
                ? insObject.StatusChanges.OrderByDescending(sc => sc.DateChanged).FirstOrDefault()
                : null;

            if (lastStatusChange == null)
            {
                var infoMessage = $"No update needed for Importer Notification with Name: {identifier}. Existing record is up to date (no status change found).";
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), infoMessage);
                return Tuple.Create(false, "noUpdate", infoMessage);
            }

            var cultureInfo = new CultureInfo("en-GB");
            DateTime.TryParse(lastStatusChange.DateChanged, cultureInfo, DateTimeStyles.None, out var updatedDate);

            if (updatedDate > existing.defraimp_lastupdated)
            {
                this.PopulateImporterNotificationFields(existing, insObject, true, countries);

                try
                {
                    this.orgSvc.Update(existing);
                }
                catch (Exception ex)
                {
                    var errorMessage = $"Error updating Importer Notification with Name: {identifier}. Exception: {ex.Message}";
                    this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                    throw new InvalidPluginExecutionException(errorMessage, ex);
                }

                this.DeleteExistingConsignmentItems(existing);
                this.ApplyConsignmentItemDetails(existing.ToEntityReference(), insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem, countries);

                var successMessage = $"Importer Notification with Name: {identifier} updated successfully based on last updated date.";
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), successMessage);
                return Tuple.Create(true, "success", successMessage);
            }

            var noUpdateMessage = $"No update needed for Importer Notification with Name: {identifier}. Existing record is up to date based on last updated date.";
            this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), noUpdateMessage);
            return Tuple.Create(false, "noUpdate", noUpdateMessage);
        }

        private void AssignEuImportsTeamOwner(defraimp_ImporterNotification importerNotification)
        {
            var teamIdValue = this.GetEnvironmentVariableValue(this.euImportsTeam);

            if (!Guid.TryParse(teamIdValue, out var teamId))
            {
                return;
            }

            var teamQuery = new QueryExpression(Team.EntityLogicalName) { ColumnSet = new ColumnSet(Team.Fields.TeamId), TopCount = 1 };
            teamQuery.Criteria.AddCondition(new ConditionExpression(Team.Fields.TeamId, ConditionOperator.Equal, teamId));

            var team = this.orgSvc.RetrieveMultiple(teamQuery).Entities.Select(e => e.ToEntity<Team>()).FirstOrDefault();
            if (team != null)
            {
                importerNotification.OwnerId = team.ToEntityReference();
            }
        }

        private Tuple<bool, string, string> TryCreateNew(INSObject insObject, Dictionary<string, defra_country> countries)
        {
            var identifier = insObject.Data.ExchangedDocument.Identifier;
            var newNotification = new defraimp_ImporterNotification { Id = Guid.NewGuid() };
            this.PopulateImporterNotificationFields(newNotification, insObject, false, countries);

            if (newNotification.defraimp_status != defraimp_importernotificationstatus.Draft)
            {
                this.AssignEuImportsTeamOwner(newNotification);
                this.AttachConsignmentItemDetails(newNotification, insObject.Data?.SpecifiedConsignment?.IncludedConsignmentItem, countries);
                try
                {
                    this.orgSvc.Create(newNotification);
                }
                catch (Exception ex)
                {
                    var errorMessage = $"Error creating Importer Notification with Name: {identifier}. Exception: {ex.Message}";
                    this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                    throw new InvalidPluginExecutionException(errorMessage, ex);
                }

                var successMessage = $"Importer Notification with Name: {identifier} created successfully.";
                this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), successMessage);
                return Tuple.Create(true, "success", successMessage);
            }

            var draftMessage = $"Importer Notification with Name: {identifier} is in Draft status. Not creating record.";
            this.logger.Log(Severity.Info, nameof(ProcessINSASBMessage), draftMessage);
            return Tuple.Create(false, "draft", draftMessage);
        }

        private HashSet<string> CollectCountryCodesFromInsObject(INSObject insObject)
        {
            var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            this.AddIfNotNull(codes, insObject.Data?.ExchangedDocument?.Issuer?.PostalAddress?.CountryId);

            var consignment = insObject.Data?.SpecifiedConsignment;
            if (consignment != null)
            {
                this.AddIfNotNull(codes, consignment.OriginCountry?.Code?.Value);
                this.AddIfNotNull(codes, consignment.ConsigneeParty?.PostalAddress?.CountryId);
                this.AddIfNotNull(codes, consignment.Importer?.PostalAddress?.CountryId);
                this.AddIfNotNull(codes, consignment.ConsignorParty?.PostalAddress?.CountryId);
                this.AddIfNotNull(codes, consignment.DespatchParty?.PostalAddress?.CountryId);
                this.AddIfNotNull(codes, consignment.DeliveryParty?.PostalAddress?.CountryId);
                this.AddIfNotNull(codes, consignment.Carrier?.PostalAddress?.CountryId);

                var instances = (consignment.IncludedConsignmentItem ?? new IncludedConsignmentItem[0])
                    .Where(item => item?.IncludedTradeLineItem != null)
                    .SelectMany(item => item.IncludedTradeLineItem)
                    .Where(lineItem => lineItem?.IndividualTradeProductInstance != null)
                    .SelectMany(lineItem => lineItem.IndividualTradeProductInstance);

                foreach (var instance in instances)
                {
                    this.AddIfNotNull(codes, instance?.PermanentLocation?.PostalAddress?.CountryId);
                }
            }

            return codes;
        }

        private void AddIfNotNull(HashSet<string> set, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                set.Add(value);
            }
        }

        private QueryExpression BuildCountryQuery(HashSet<string> countryCodes)
        {
            var filter = new FilterExpression(LogicalOperator.Or);
            foreach (var code in countryCodes)
            {
                filter.AddCondition(defra_country.Fields.defra_isocodealpha2, ConditionOperator.Equal, code);
            }

            return new QueryExpression(defra_country.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(
                    defra_country.Fields.defra_countryId,
                    defra_country.Fields.defra_isocodealpha2,
                    defra_country.Fields.defra_name),
                Criteria = filter,
            };
        }

        private Dictionary<string, defra_country> BuildCountryDictionary(HashSet<string> countryCodes, EntityCollection results)
        {
            var dictionary = new Dictionary<string, defra_country>(StringComparer.OrdinalIgnoreCase);

            foreach (var entity in results.Entities)
            {
                var country = entity.ToEntity<defra_country>();
                if (!string.IsNullOrWhiteSpace(country.defra_isocodealpha2))
                {
                    dictionary[country.defra_isocodealpha2] = country;
                }
            }

            foreach (var code in countryCodes)
            {
                if (!dictionary.ContainsKey(code))
                {
                    this.logger.Log(Severity.Warning, nameof(ProcessINSASBMessage), $"Country with ISO code '{code}' not found in Dataverse.");
                }
            }

            return dictionary;
        }

        private void ApplyOriginDetails(defraimp_ImporterNotification importerNotification, SpecifiedConsignment consignment, Dictionary<string, defra_country> countries)
        {
            if (!string.IsNullOrWhiteSpace(consignment.OriginCountry?.Code?.Value) && countries.TryGetValue(consignment.OriginCountry.Code.Value, out var originCountry))
            {
                importerNotification.defraimp_CountryofOriginId = originCountry.ToEntityReference();
            }

            if (consignment.OriginCountry?.SubordinateTradeCountrySubDivision != null)
            {
                importerNotification.defraimp_commoditiesregionoforigin =
                    consignment.OriginCountry.SubordinateTradeCountrySubDivision.Identifier;
            }
        }

        private void ApplyConsigneeDetails(defraimp_ImporterNotification importerNotification, Party consignee, Dictionary<string, defra_country> countries)
        {
            if (consignee == null)
            {
                return;
            }

            importerNotification.defraimp_consigneecompanyname = consignee.Name;

            if (consignee.PostalAddress != null)
            {
                var address = consignee.PostalAddress;
                importerNotification.defraimp_consigneeaddressaddressline1 = address.LineOne;
                importerNotification.defraimp_consigneeaddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_consigneeaddresscity = address.CityName;
                importerNotification.defraimp_consigneeaddresspostalzipcode = address.PostcodeCode;

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_ConsigneeAddressCountryId = country.ToEntityReference();
                }
            }

            if (consignee.DefinedContact != null && consignee.DefinedContact.Length > 0)
            {
                var contact = consignee.DefinedContact[0];
                importerNotification.defraimp_consigneeaddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_consigneeaddresstelephone = contact.TelephoneUniversalCommunication;
            }
        }

        private void ApplyImporterDetails(defraimp_ImporterNotification importerNotification, Party importer, Dictionary<string, defra_country> countries)
        {
            if (importer == null)
            {
                return;
            }

            importerNotification.defraimp_importercompanyname = importer.Name;

            if (importer.PostalAddress != null)
            {
                var address = importer.PostalAddress;
                importerNotification.defraimp_importeraddressaddressline1 = address.LineOne;
                importerNotification.defraimp_importeraddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_importeraddresscity = address.CityName;
                importerNotification.defraimp_importeraddresspostalzipcode = address.PostcodeCode;

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_ImporterAddressCountryid = country.ToEntityReference();
                }
            }

            if (importer.DefinedContact != null && importer.DefinedContact.Length > 0)
            {
                var contact = importer.DefinedContact[0];
                importerNotification.defraimp_importeraddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_importeraddresstelephone = contact.TelephoneUniversalCommunication;
            }
        }

        private void ApplyConsignorDetails(defraimp_ImporterNotification importerNotification, Party consignor, Dictionary<string, defra_country> countries)
        {
            if (consignor == null)
            {
                return;
            }

            importerNotification.defraimp_consignorcompanyname = consignor.Name;

            if (consignor.PostalAddress != null)
            {
                var address = consignor.PostalAddress;
                importerNotification.defraimp_consignoraddressaddressline1 = address.LineOne;
                importerNotification.defraimp_consignoraddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_consignoraddresscity = address.CityName;
                importerNotification.defraimp_consignoraddresspostalzipcode = address.PostcodeCode;

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_ConsignorAddressCountryid = country.ToEntityReference();
                }
            }

            if (consignor.DefinedContact != null && consignor.DefinedContact.Length > 0)
            {
                var contact = consignor.DefinedContact[0];
                importerNotification.defraimp_consignoraddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_consignoraddresstelephone = contact.TelephoneUniversalCommunication;
            }
        }

        private void ApplyPlaceOfOriginDetails(defraimp_ImporterNotification importerNotification, Party despatchParty, Dictionary<string, defra_country> countries)
        {
            if (despatchParty == null)
            {
                return;
            }

            importerNotification.defraimp_PlaceofOriginCompanyName = despatchParty.Name;

            if (despatchParty.PostalAddress != null)
            {
                var address = despatchParty.PostalAddress;
                importerNotification.defraimp_PlaceofOriginAddressLine1 = address.LineOne;
                importerNotification.defraimp_PlaceofOriginAddressLine2 = address.LineTwo;
                importerNotification.defraimp_PlaceofOriginCity = address.CityName;
                importerNotification.defraimp_PlaceofOriginPostcode = address.PostcodeCode;

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_PlaceofOriginCountryId = country.ToEntityReference();
                }
            }

            if (despatchParty.DefinedContact != null && despatchParty.DefinedContact.Length > 0)
            {
                var contact = despatchParty.DefinedContact[0];
                importerNotification.defraimp_PlaceofOriginEmail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_PlaceofOriginPhone = contact.TelephoneUniversalCommunication;
            }
        }

        private void ApplyPlaceOfDestinationDetails(defraimp_ImporterNotification importerNotification, SpecifiedConsignment consignment, Dictionary<string, defra_country> countries)
        {
            var deliveryParty = consignment.DeliveryParty;

            if (deliveryParty == null)
            {
                return;
            }

            importerNotification.defraimp_placeofdestinationcompanyname = deliveryParty.Name;

            if (deliveryParty.PostalAddress != null)
            {
                var address = deliveryParty.PostalAddress;
                importerNotification.defraimp_placeofdestinationaddressaddressline1 = address.LineOne;
                importerNotification.defraimp_placeofdestinationaddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_placeofdestinationaddresscity = address.CityName;
                importerNotification.defraimp_placeofdestinationaddresspostalzipcode = address.PostcodeCode;

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_PlaceofDestinationCountryid = country.ToEntityReference();
                }
            }

            if (deliveryParty.DefinedContact != null && deliveryParty.DefinedContact.Length > 0)
            {
                var contact = deliveryParty.DefinedContact[0];
                importerNotification.defraimp_placeofdestinationaddressemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_placeofdestinationaddresstelephone = contact.TelephoneUniversalCommunication;
            }

            importerNotification.defraimp_isplaceofdestinationthepermanentaddress =
                this.ResolvePermanentAddressFlag(consignment, deliveryParty.PostalAddress);
        }

        private bool? ResolvePermanentAddressFlag(SpecifiedConsignment consignment, PostalAddress destinationAddress)
        {
            var firstItem = consignment.IncludedConsignmentItem?.Length > 0
                ? consignment.IncludedConsignmentItem[0]
                : null;

            var tradeLineItem = firstItem?.IncludedTradeLineItem?.Length > 0
                ? firstItem.IncludedTradeLineItem[0]
                : null;

            var productInstance = tradeLineItem?.IndividualTradeProductInstance?.Length > 0
                ? tradeLineItem.IndividualTradeProductInstance[0]
                : null;

            if (productInstance?.PermanentLocation == null)
            {
                return null;
            }

            return this.IsSameAddress(destinationAddress, productInstance.PermanentLocation.PostalAddress);
        }

        private void ApplyTransporterDetails(defraimp_ImporterNotification importerNotification, Party transporter, Dictionary<string, defra_country> countries)
        {
            if (transporter == null)
            {
                return;
            }

            importerNotification.defraimp_transportercompanyname = transporter.Name;
            importerNotification.defraimp_transporterapprovalnumber = transporter.Identifier;

            if (transporter.PostalAddress != null)
            {
                var address = transporter.PostalAddress;
                importerNotification.defraimp_transporteraddressaddressline1 = address.LineOne;
                importerNotification.defraimp_transporteraddressaddressline2 = address.LineTwo;
                importerNotification.defraimp_transporteraddresscity = address.CityName;
                importerNotification.defraimp_transporteraddresspostalzipcode = address.PostcodeCode;

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var country))
                {
                    importerNotification.defraimp_TransporterAddressCountryid = country.ToEntityReference();
                }
            }

            // TODO - check we want to take first party type code in this scenario
            if (transporter.PartyTypeCode != null && transporter.PartyTypeCode.Length > 0)
            {
                importerNotification.defraimp_transportertype = transporter.PartyTypeCode[0].Value;
            }
        }

        private void ApplyTransportMovementDetails(defraimp_ImporterNotification importerNotification, SpecifiedConsignment consignment)
        {
            if (consignment.MainCarriageLogisticsTransportMovement == null ||
                consignment.MainCarriageLogisticsTransportMovement.Length == 0)
            {
                return;
            }

            var transport = consignment.MainCarriageLogisticsTransportMovement[0];

            if (transport.ArrivalEvent != null && transport.ArrivalEvent.Length > 0)
            {
                var cultureInfo = new CultureInfo("en-GB");
                importerNotification.defraimp_ArrivalDate = DateTime.TryParse(
                    transport.ArrivalEvent[0].ScheduledOccurrenceDateTime, cultureInfo, DateTimeStyles.None, out var arrivalDate)
                    ? arrivalDate
                    : (DateTime?)null;
            }

            importerNotification.defraimp_MeansofTransporttoEntryPointType = this.ResolveMeansOfTransportType(transport.ModeCode);
            importerNotification.defraimp_MeansofTransporttoEntryPointId = transport.Identifier;

            if (transport.TransportContractRelatedReferencedDocument != null &&
                transport.TransportContractRelatedReferencedDocument.Length > 0)
            {
                importerNotification.defraimp_MeansofTransporttoEntryPointDocument =
                    transport.TransportContractRelatedReferencedDocument[0].Identifier;
            }
        }

        private string ResolveMeansOfTransportType(int? modeCode)
        {
            switch (modeCode)
            {
                case 1: return "Ship";
                case 2: return "Railway Wagon";
                case 3: return "Road Vehicle";
                case 4: return "Aeroplane";
                default: return null;
            }
        }

        private defraimp_importernotificationstatus ResolveNotificationStatus(string statusCode)
        {
            switch (statusCode)
            {
                case "SUBMITTED":
                    return defraimp_importernotificationstatus.Submitted;
                case "AMEND":
                    return defraimp_importernotificationstatus.Amend;
                case "DRAFT":
                    return defraimp_importernotificationstatus.Draft;
                case "DELETED":
                    return defraimp_importernotificationstatus.Deleted;
                default:
                    throw new InvalidOperationException($"Unsupported notification status code '{statusCode}'.");
            }
        }

        private void ApplyIssuerDetails(defraimp_ImporterNotification importerNotification, Party issuer, Dictionary<string, defra_country> countries)
        {
            if (issuer == null)
            {
                return;
            }

            importerNotification.defraimp_personresponsiblecompanyname = issuer.Name;

            if (issuer.PostalAddress != null)
            {
                var address = issuer.PostalAddress;
                importerNotification.defraimp_personresponsibleaddress =
                    this.FormatAddress(address.LineOne, address.LineTwo, address.CityName, address.PostcodeCode);

                if (!string.IsNullOrWhiteSpace(address.CountryId) && countries.TryGetValue(address.CountryId, out var personResponsibleCountry))
                {
                    importerNotification.defraimp_PersonResponsibleCountryId = personResponsibleCountry.ToEntityReference();
                }
            }

            if (issuer.DefinedContact != null && issuer.DefinedContact.Length > 0)
            {
                var contact = issuer.DefinedContact[0];
                importerNotification.defraimp_personresponsiblename = contact.PersonName;
                importerNotification.defraimp_personresponsibleemail = contact.EmailURIUniversalCommunication;
                importerNotification.defraimp_personresponsiblephone = contact.TelephoneUniversalCommunication;
            }
        }

        private void ApplyConsignmentItemDetails(EntityReference importerNotification, IncludedConsignmentItem[] includedConsignmentItem, Dictionary<string, defra_country> countries)
        {
            if (includedConsignmentItem == null || includedConsignmentItem.Length == 0)
            {
                return;
            }

            foreach (var consignmentItem in includedConsignmentItem)
            {
                if (consignmentItem == null)
                {
                    continue;
                }

                var includedTradeLineItems = consignmentItem.IncludedTradeLineItem;

                if (includedTradeLineItems == null || includedTradeLineItems.Length == 0)
                {
                    continue;
                }

                var createRequests = new OrganizationRequestCollection();

                //var animalCreateRequests = new OrganizationRequestCollection();

                foreach (var lineItem in includedTradeLineItems)
                {
                    if (lineItem == null)
                    {
                        continue;
                    }

                    var commodityComplement = this.BuildCommodityComplement(importerNotification, lineItem, true, countries);
                    try
                    {
                        this.orgSvc.Create(commodityComplement);
                    }
                    catch (Exception ex)
                    {
                        var errorMessage = $"Error creating Commodity Complement for Importer Notification with ID: {importerNotification.Id}. Exception: {ex.Message}";
                        this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                        throw new InvalidPluginExecutionException(errorMessage, ex);
                    }
                    //createRequests.Add(new CreateRequest { Target = commodityComplement });

                    //if (lineItem.IndividualTradeProductInstance != null)
                    //{
                    //    foreach (var instance in lineItem.IndividualTradeProductInstance)
                    //    {
                    //        if (instance == null || (instance.PermanentLocation == null && (instance.Identifier == null || instance.Identifier.Length == 0)))
                    //        {
                    //            continue;
                    //        }

                    //        var animal = this.BuildAnimal(instance, lineItem.ScientificName, importerNotification, countries);
                    //        animalCreateRequests.Add(new CreateRequest { Target = animal });
                    //    }
                    //}
                }

                //if (createRequests.Count > 0)
                //{
                //    this.ExecuteMultiple(createRequests);
                //}

                //if (animalCreateRequests.Count > 0)
                //{
                //    this.ExecuteMultiple(animalCreateRequests);
                //}
            }
        }

        private void AttachConsignmentItemDetails(defraimp_ImporterNotification importerNotification, IncludedConsignmentItem[] includedConsignmentItem, Dictionary<string, defra_country> countries)
        {
            if (includedConsignmentItem == null || includedConsignmentItem.Length == 0)
            {
                return;
            }

            EntityCollection relatedCommodityComplements = new EntityCollection();

            foreach (var consignmentItem in includedConsignmentItem)
            {
                if (consignmentItem == null)
                {
                    continue;
                }

                var includedTradeLineItems = consignmentItem.IncludedTradeLineItem;

                if (includedTradeLineItems == null || includedTradeLineItems.Length == 0)
                {
                    continue;
                }

                foreach (var lineItem in includedTradeLineItems)
                {
                    if (lineItem == null)
                    {
                        continue;
                    }

                    var commodityComplement = this.BuildCommodityComplement(importerNotification.ToEntityReference(), lineItem, false, countries);
                    relatedCommodityComplements.Entities.Add(commodityComplement);
                }
            }

            if (relatedCommodityComplements.Entities.Count > 0)
            {
                var relationship = new Relationship(defraimp_commoditycomplement.Fields.defraimp_importernotification_defraimp_commoditycomplement_ImporterNotification);
                importerNotification.RelatedEntities.Add(relationship, relatedCommodityComplements);
            }
        }

        private void DeleteExistingConsignmentItems(defraimp_ImporterNotification existing)
        {
            var query = new QueryExpression(defraimp_commoditycomplement.EntityLogicalName);
            query.Criteria.AddCondition(new ConditionExpression(defraimp_commoditycomplement.Fields.defraimp_ImporterNotificationId, ConditionOperator.Equal, existing.Id));
            query.ColumnSet = new ColumnSet();

            var results = this.orgSvc.RetrieveMultiple(query);

            var deleteRequests = new OrganizationRequestCollection();

            foreach (var commodity in results.Entities)
            {
                try
                {
                    this.orgSvc.Delete(defraimp_commoditycomplement.EntityLogicalName, commodity.Id);

                }
                catch (Exception ex)
                {
                    var errorMessage = $"Error deleting Commodity Complement with ID: {commodity.Id}. Exception: {ex.Message}";
                    this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                    throw new InvalidPluginExecutionException(errorMessage, ex);
                }
            }
        }

        private bool TryDeserializeMessage(string message, out INSObject insObject, out string errorMessage)
        {
            try
            {
                insObject = message.FromJSON<INSObject>();
                errorMessage = null;
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = $"Error deserializing message: {ex.Message}";
                this.logger.Log(Severity.Error, nameof(ProcessINSASBMessage), errorMessage);
                throw new InvalidPluginExecutionException(errorMessage, ex);
            }
        }

        private defraimp_ImporterNotification FindExistingNotification(string identifier)
        {
            var query = new QueryExpression(defraimp_ImporterNotification.EntityLogicalName);
            query.Criteria.AddCondition(new ConditionExpression(defraimp_ImporterNotification.Fields.defraimp_Name, ConditionOperator.Equal, identifier));
            query.ColumnSet = new ColumnSet(new string[]
            {
                defraimp_ImporterNotification.Fields.defraimp_Name,
                defraimp_ImporterNotification.Fields.defraimp_AggregateVersion,
                defraimp_ImporterNotification.Fields.defraimp_lastupdated,
            });

            var results = this.orgSvc.RetrieveMultiple(query);
            return results.Entities.Count > 0
                ? results.Entities[0].ToEntity<defraimp_ImporterNotification>()
                : null;
        }

        private defraimp_importernotificationtype ResolveNotificationType(string type)
        {
            return !string.IsNullOrWhiteSpace(type) && type.Equals("GBN-AG", StringComparison.OrdinalIgnoreCase)
                ? defraimp_importernotificationtype.GBNAG
                : defraimp_importernotificationtype.CHEDA;
        }

        private void ApplySubmissionDetails(defraimp_ImporterNotification importerNotification, INSObject insObject)
        {
            var submittedStatusChange = GetStatusChange(insObject, sc => sc.Status == "SUBMITTED", ascending: true);

            if (submittedStatusChange == null)
            {
                return;
            }

            var cultureInfo = new CultureInfo("en-GB");
            if (DateTime.TryParse(submittedStatusChange.DateChanged, cultureInfo, DateTimeStyles.None, out var submissionDate))
            {
                importerNotification.defraimp_submissiondate = submissionDate;
            }

            if (submittedStatusChange.Actor != null)
            {
                importerNotification.defraimp_submittedbydisplayname = submittedStatusChange.Actor.DisplayName;
            }
        }

        private void ApplyLastUpdatedDetails(defraimp_ImporterNotification importerNotification, INSObject insObject)
        {
            var lastStatusChange = GetStatusChange(insObject, sc => true, ascending: false);

            if (lastStatusChange == null)
            {
                return;
            }

            var cultureInfo = new CultureInfo("en-GB");
            if (DateTime.TryParse(lastStatusChange.DateChanged, cultureInfo, DateTimeStyles.None, out var updatedDate))
            {
                importerNotification.defraimp_lastupdated = updatedDate;
            }

            if (lastStatusChange.Actor != null)
            {
                importerNotification.defraimp_lastupdatedbydisplayname = lastStatusChange.Actor.DisplayName;
            }
        }

        private string GetEnvironmentVariableValue(string schemaName)
        {
            var query = new QueryExpression(EnvironmentVariableDefinition.EntityLogicalName);
            query.Criteria.AddCondition(new ConditionExpression(EnvironmentVariableDefinition.Fields.SchemaName, ConditionOperator.Equal, schemaName));
            query.ColumnSet = new ColumnSet(EnvironmentVariableDefinition.Fields.DefaultValue);

            var valueLink = query.AddLink(
                EnvironmentVariableValue.EntityLogicalName,
                EnvironmentVariableDefinition.Fields.EnvironmentVariableDefinitionId,
                EnvironmentVariableValue.Fields.EnvironmentVariableDefinitionId,
                JoinOperator.LeftOuter);
            valueLink.EntityAlias = "envvarvalue";
            valueLink.Columns = new ColumnSet(EnvironmentVariableValue.Fields.Value);

            var definition = this.orgSvc.RetrieveMultiple(query).Entities.FirstOrDefault();
            if (definition == null)
            {
                return null;
            }

            var currentValue = definition.GetAttributeValue<AliasedValue>("envvarvalue." + EnvironmentVariableValue.Fields.Value)?.Value as string;

            var value = string.IsNullOrWhiteSpace(currentValue)
                ? definition.GetAttributeValue<string>(EnvironmentVariableDefinition.Fields.DefaultValue)
                : currentValue;

            return value;
        }
    }
}
