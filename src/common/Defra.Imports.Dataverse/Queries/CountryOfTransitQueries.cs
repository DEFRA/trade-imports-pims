namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Read-only queries over the countries of transit of an importer notification and over the countries that they
    /// refer to. Both are built as query expressions and run directly on the organisation service, as the legacy plug-in
    /// ran them. The country query cannot be written in LINQ, because its filter is built from a variable number of
    /// alternatives. The query over the links is kept in the same form so that it is sent exactly as before and does
    /// not depend on the host returning early-bound entities, which a LINQ projection over the link table would.
    /// </summary>
    public class CountryOfTransitQueries
    {
        private const int Alpha2Length = 2;
        private const int Alpha3Length = 3;

        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="CountryOfTransitQueries"/> class.</summary>
        /// <param name="service">The organisation service that runs the queries.</param>
        public CountryOfTransitQueries(IOrganizationService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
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
        public IReadOnlyList<Guid> GetCountryIdsOfTransit(Guid notificationId)
        {
            var query = new QueryExpression(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(
                    defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid,
                    defraimp_ImporterNotification_CountriesofTransit.Fields.defraimp_importernotificationid),
            };
            query.Criteria.AddCondition(
                new ConditionExpression(
                    defraimp_ImporterNotification_CountriesofTransit.Fields.defraimp_importernotificationid,
                    ConditionOperator.Equal,
                    notificationId));

            // TODO: a link that holds no country is read as the empty identifier and disassociated as such. This is
            // preserved from the legacy plug-in and should be investigated.
            return this.service.RetrieveMultiple(query).Entities
                .Select(link => link.GetAttributeValue<Guid>(defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid))
                .ToList();
        }

        /// <summary>
        /// Finds the countries that match any of the entries. Each entry is trimmed and matched by its length: two
        /// characters against the alpha-2 ISO code, three against the alpha-3 ISO code and any other length against
        /// the name. The read is not paged, ordered or filtered on state.
        /// </summary>
        /// <param name="entries">The country codes or names.</param>
        /// <returns>A reference to each country found, in the order returned.</returns>
        public IReadOnlyList<EntityReference> FindCountries(IEnumerable<string> entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            var query = new QueryExpression(defra_country.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(defra_country.Fields.defra_countryId),
            };

            var filter = new FilterExpression(LogicalOperator.Or);
            foreach (var entry in entries)
            {
                // TODO: an empty entry (a trailing or doubled comma) is matched against the name as an empty string,
                // duplicates are not removed, and an inactive country can match. These are preserved from the legacy
                // plug-in and should be investigated.
                var sanitised = entry.Trim();
                var attribute = sanitised.Length == Alpha2Length
                    ? defra_country.Fields.defra_isocodealpha2
                    : sanitised.Length == Alpha3Length
                        ? defra_country.Fields.defra_isocodealpha3
                        : defra_country.Fields.defra_name;
                filter.AddCondition(new ConditionExpression(attribute, ConditionOperator.Equal, sanitised));
            }

            query.Criteria = filter;
            return this.service.RetrieveMultiple(query).Entities
                .Select(country => new EntityReference(country.LogicalName, country.Id))
                .ToList();
        }
    }
}
