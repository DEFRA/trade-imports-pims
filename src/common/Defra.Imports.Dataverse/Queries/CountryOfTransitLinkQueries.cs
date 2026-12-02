namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Read-only queries over the links between a record and its countries of transit: the links of an import record
    /// and the links of an importer notification. Both are built as query expressions and run directly on the
    /// organisation service, as the legacy activity ran them, so that they are sent exactly as before and do not depend
    /// on the host returning early-bound entities.
    /// </summary>
    public class CountryOfTransitLinkQueries
    {
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="CountryOfTransitLinkQueries"/> class.</summary>
        /// <param name="service">The organisation service that runs the queries.</param>
        public CountryOfTransitLinkQueries(IOrganizationService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>
        /// Gets the identifiers of the countries that are linked to the import record as countries of transit. The
        /// read is not paged, so only the first page that Dataverse returns is used.
        /// </summary>
        /// <param name="importRecordId">The identifier of the import record.</param>
        /// <returns>
        /// One identifier for each link. A link that holds no country gives the empty identifier, as the legacy code
        /// read it.
        /// </returns>
        public IReadOnlyList<Guid> GetCountryIdsOfImportRecord(Guid importRecordId)
        {
            return this.GetCountryIds(
                defraimp_importapplication_defra_country.EntityLogicalName,
                defraimp_importapplication_defra_country.Fields.defraimp_importapplicationid,
                defraimp_importapplication_defra_country.Fields.defra_countryid,
                importRecordId);
        }

        /// <summary>
        /// Gets the identifiers of the countries that are linked to the importer notification as countries of transit.
        /// The read is not paged, so only the first page that Dataverse returns is used.
        /// </summary>
        /// <param name="notificationId">The identifier of the importer notification.</param>
        /// <returns>
        /// One identifier for each link. A link that holds no country gives the empty identifier, as the legacy code
        /// read it.
        /// </returns>
        public IReadOnlyList<Guid> GetCountryIdsOfNotification(Guid notificationId)
        {
            return this.GetCountryIds(
                defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName,
                defraimp_ImporterNotification_CountriesofTransit.Fields.defraimp_importernotificationid,
                defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid,
                notificationId);
        }

        private IReadOnlyList<Guid> GetCountryIds(string linkTable, string lookupAttribute, string countryAttribute, Guid recordId)
        {
            var query = new QueryExpression(linkTable)
            {
                ColumnSet = new ColumnSet(countryAttribute),
            };
            query.Criteria.AddCondition(new ConditionExpression(lookupAttribute, ConditionOperator.Equal, recordId));

            // TODO: a link that holds no country is read as the empty identifier. This is preserved from the legacy
            // activity and should be investigated.
            return this.service.RetrieveMultiple(query).Entities
                .Select(link => link.GetAttributeValue<Guid>(countryAttribute))
                .ToList();
        }
    }
}
