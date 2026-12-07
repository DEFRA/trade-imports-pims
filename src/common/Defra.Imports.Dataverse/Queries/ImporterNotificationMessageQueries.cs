namespace Defra.Imports.Dataverse.Queries
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;

    /// <summary>
    /// Read-only queries used to upsert an importer notification from a service bus message. They are built as
    /// <see cref="QueryExpression"/> values, as the legacy processor built them, so that the columns requested and
    /// the single filter over a variable number of country codes are exactly the ones it sent.
    /// </summary>
    public class ImporterNotificationMessageQueries
    {
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationMessageQueries"/> class.</summary>
        /// <param name="service">The current invocation's organisation service.</param>
        public ImporterNotificationMessageQueries(IOrganizationService service)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <summary>
        /// Finds the importer notification that has the given name. The first match returned is used, and only the
        /// name, aggregate version and last updated date are retrieved.
        /// </summary>
        /// <param name="name">The name of the notification, matched with equality.</param>
        /// <returns>The notification, or null if there is none.</returns>
        public defraimp_ImporterNotification FindByName(string name)
        {
            var query = new QueryExpression(defraimp_ImporterNotification.EntityLogicalName);
            query.Criteria.AddCondition(new ConditionExpression(defraimp_ImporterNotification.Fields.defraimp_Name, ConditionOperator.Equal, name));
            query.ColumnSet = new ColumnSet(new string[]
            {
                defraimp_ImporterNotification.Fields.defraimp_Name,
                defraimp_ImporterNotification.Fields.defraimp_AggregateVersion,
                defraimp_ImporterNotification.Fields.defraimp_lastupdated,
            });

            var results = this.service.RetrieveMultiple(query);
            return results.Entities.Count > 0
                ? results.Entities[0].ToEntity<defraimp_ImporterNotification>()
                : null;
        }

        /// <summary>
        /// Retrieves the countries that have any of the given ISO alpha-2 codes in one query, with an OR filter.
        /// </summary>
        /// <param name="isoCodes">The ISO alpha-2 codes. The caller supplies at least one.</param>
        /// <returns>The countries found, with their identifier, code and name.</returns>
        public IReadOnlyList<defra_country> FindCountriesByIsoCodes(IEnumerable<string> isoCodes)
        {
            if (isoCodes == null)
            {
                throw new ArgumentNullException(nameof(isoCodes));
            }

            var filter = new FilterExpression(LogicalOperator.Or);
            foreach (var code in isoCodes)
            {
                filter.AddCondition(defra_country.Fields.defra_isocodealpha2, ConditionOperator.Equal, code);
            }

            var query = new QueryExpression(defra_country.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(
                    defra_country.Fields.defra_countryId,
                    defra_country.Fields.defra_isocodealpha2,
                    defra_country.Fields.defra_name),
                Criteria = filter,
            };

            return this.service.RetrieveMultiple(query).Entities.Select(entity => entity.ToEntity<defra_country>()).ToList();
        }

        /// <summary>
        /// Finds the team that has the given identifier. Only the team identifier is retrieved, as the team is wanted
        /// to own a record, and at most one team is requested.
        /// </summary>
        /// <param name="teamId">The identifier of the team.</param>
        /// <returns>The team, or null if there is none.</returns>
        public Team FindTeam(Guid teamId)
        {
            var query = new QueryExpression(Team.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(Team.Fields.TeamId),
                TopCount = 1,
            };
            query.Criteria.AddCondition(new ConditionExpression(Team.Fields.TeamId, ConditionOperator.Equal, teamId));

            return this.service.RetrieveMultiple(query).Entities.Select(entity => entity.ToEntity<Team>()).FirstOrDefault();
        }

        /// <summary>Retrieves the identifiers of the commodity complements of an importer notification.</summary>
        /// <param name="importerNotificationId">The identifier of the importer notification.</param>
        /// <returns>The identifiers of its commodity complements, which may be none.</returns>
        public IReadOnlyList<Guid> GetCommodityComplementIds(Guid importerNotificationId)
        {
            var query = new QueryExpression(defraimp_commoditycomplement.EntityLogicalName);
            query.Criteria.AddCondition(new ConditionExpression(defraimp_commoditycomplement.Fields.defraimp_ImporterNotificationId, ConditionOperator.Equal, importerNotificationId));
            query.ColumnSet = new ColumnSet();

            return this.service.RetrieveMultiple(query).Entities.Select(entity => entity.Id).ToList();
        }
    }
}
