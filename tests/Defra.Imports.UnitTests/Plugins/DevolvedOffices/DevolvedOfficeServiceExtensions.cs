namespace Defra.Imports.UnitTests.Plugins.DevolvedOffices
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;

    // Test-local set-up for the devolved office plug-ins. The shared ReturnsRecords answers every query for a table with
    // the same records, but these plug-ins read the postcode regions once per prefix, so each read must be answered by
    // the prefix it asks for. The set-up answers a legacy RetrieveMultiple and an early-bound LINQ Execute alike, so the
    // same tests run before and after the migration. Reads for the table are counted with VerifyQueried.
    internal static class DevolvedOfficeServiceExtensions
    {
        public const string TeamLogicalName = "team";

        // Answers each postcode region read with the region whose prefix is the one asked for, or with nothing. The
        // returned list holds the prefix of each read, in order.
        public static IList<string> ReturnsPostcodeRegions(this Mock<IOrganizationService> service, params defraimp_postcoderegion[] regions)
        {
            var prefixes = new List<string>();

            EntityCollection Answer(QueryExpression query)
            {
                var condition = query.Criteria.Conditions.Single();
                if (condition.AttributeName != defraimp_postcoderegion.Fields.defraimp_postcodeprefix || condition.Operator != ConditionOperator.Equal)
                {
                    throw new InvalidOperationException("The postcode region read must match the prefix with equality.");
                }

                var prefix = (string)condition.Values.Single();
                prefixes.Add(prefix);
                return new EntityCollection(
                    regions.Where(region => string.Equals(region.defraimp_postcodeprefix, prefix, StringComparison.OrdinalIgnoreCase)).Cast<Entity>().ToList())
                {
                    EntityName = defraimp_postcoderegion.EntityLogicalName,
                };
            }

            service
                .Setup(value => value.Execute(It.Is<OrganizationRequest>(request => IsPostcodeRegionRead(request))))
                .Returns<OrganizationRequest>(request => new RetrieveMultipleResponse
                {
                    Results = new ParameterCollection { { "EntityCollection", Answer((QueryExpression)((RetrieveMultipleRequest)request).Query) } },
                });
            service
                .Setup(value => value.RetrieveMultiple(It.Is<QueryBase>(query => IsPostcodeRegionRead(query))))
                .Returns<QueryBase>(query => Answer((QueryExpression)query));
            return prefixes;
        }

        // The unknown devolved office is read from the configuration parameters, by key.
        public static IList<QueryExpression> ReturnsUnknownDevolvedOffice(this Mock<IOrganizationService> service, string value)
        {
            return service.ReturnsRecords(
                defraexp_configurationparameter.EntityLogicalName,
                new defraexp_configurationparameter { Id = Guid.NewGuid(), defraexp_Value = value });
        }

        public static defraimp_postcoderegion Region(string prefix, Guid devolvedOfficeId)
        {
            var id = Guid.NewGuid();
            return new defraimp_postcoderegion
            {
                Id = id,
                defraimp_postcoderegionId = id,
                defraimp_postcodeprefix = prefix,
                defraimp_DevolvedOffice = new EntityReference(TeamLogicalName, devolvedOfficeId),
            };
        }

        private static bool IsPostcodeRegionRead(OrganizationRequest request)
        {
            return request is RetrieveMultipleRequest retrieve && IsPostcodeRegionRead(retrieve.Query);
        }

        private static bool IsPostcodeRegionRead(QueryBase query)
        {
            return query is QueryExpression expression && expression.EntityName == defraimp_postcoderegion.EntityLogicalName;
        }
    }
}
