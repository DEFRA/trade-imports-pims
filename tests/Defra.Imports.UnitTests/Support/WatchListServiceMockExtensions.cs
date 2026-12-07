namespace Defra.Imports.UnitTests.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;

    internal static class WatchListServiceMockExtensions
    {
        // Answers a query for the table whichever way it reaches the service: a legacy QueryExpression read arrives as
        // RetrieveMultiple, and an early-bound LINQ read arrives as Execute(RetrieveMultipleRequest). One set-up therefore
        // serves a component before and after its migration. Supplying no records simulates a query that matches nothing.
        // The returned list records each query for the table, so tests can assert what was asked for.
        public static IList<QueryExpression> ReturnsRecords(
            this Mock<IOrganizationService> service, string logicalName, params Entity[] records)
        {
            var queries = new List<QueryExpression>();
            var collection = new EntityCollection(records.ToList()) { EntityName = logicalName };
            var response = new RetrieveMultipleResponse
            {
                Results = new ParameterCollection
                {
                    { "EntityCollection", collection },
                },
            };

            service
                .Setup(value => value.Execute(It.Is<OrganizationRequest>(request => IsFor(request, logicalName))))
                .Callback<OrganizationRequest>(request => queries.Add((QueryExpression)((RetrieveMultipleRequest)request).Query))
                .Returns(response);
            service
                .Setup(value => value.RetrieveMultiple(It.Is<QueryBase>(query => IsFor(query, logicalName))))
                .Callback<QueryBase>(query => queries.Add((QueryExpression)query))
                .Returns(collection);
            return queries;
        }

        // Answers a read of one environment variable, identified by its schema name, whichever way it reaches the service.
        // The default value is that of the definition and the override is the value of its environment variable value
        // record, returned as the linked, aliased attribute that the query asks for. A null default simulates a variable
        // whose definition does not exist. Other variables are unaffected, so a test can declare several.
        public static IList<QueryExpression> ReturnsEnvironmentVariable(
            this Mock<IOrganizationService> service, string schemaName, string defaultValue, string overrideValue = null)
        {
            var queries = new List<QueryExpression>();
            var records = new List<Entity>();
            if (defaultValue != null)
            {
                var definition = new EnvironmentVariableDefinition { Id = Guid.NewGuid(), DefaultValue = defaultValue };
                if (overrideValue != null)
                {
                    definition["envvarvalue." + EnvironmentVariableValue.Fields.Value] =
                        new AliasedValue(EnvironmentVariableValue.EntityLogicalName, EnvironmentVariableValue.Fields.Value, overrideValue);
                }

                records.Add(definition);
            }

            var collection = new EntityCollection(records) { EntityName = EnvironmentVariableDefinition.EntityLogicalName };
            var response = new RetrieveMultipleResponse
            {
                Results = new ParameterCollection
                {
                    { "EntityCollection", collection },
                },
            };

            service
                .Setup(value => value.Execute(It.Is<OrganizationRequest>(request => IsEnvironmentVariableQuery(request, schemaName))))
                .Callback<OrganizationRequest>(request => queries.Add((QueryExpression)((RetrieveMultipleRequest)request).Query))
                .Returns(response);
            service
                .Setup(value => value.RetrieveMultiple(It.Is<QueryBase>(query => IsEnvironmentVariableQuery(query, schemaName))))
                .Callback<QueryBase>(query => queries.Add((QueryExpression)query))
                .Returns(collection);
            return queries;
        }

        // Returns each set of records in turn, one per query for the table, so a test can supply different results to
        // successive reads of the same table. A further query than there are sets fails the test.
        public static IList<QueryExpression> ReturnsRecordsInSequence(
            this Mock<IOrganizationService> service, string logicalName, params Entity[][] sets)
        {
            var queries = new List<QueryExpression>();
            var responses = new Queue<OrganizationResponse>(sets.Select(records => (OrganizationResponse)new RetrieveMultipleResponse
            {
                Results = new ParameterCollection
                {
                    { "EntityCollection", new EntityCollection(records.ToList()) { EntityName = logicalName } },
                },
            }));

            service
                .Setup(value => value.Execute(It.Is<OrganizationRequest>(request => IsFor(request, logicalName))))
                .Callback<OrganizationRequest>(request => queries.Add((QueryExpression)((RetrieveMultipleRequest)request).Query))
                .Returns(() => responses.Dequeue());
            return queries;
        }

        // Counts the queries sent for a table, whichever way each reached the service (see ReturnsRecords).
        public static void VerifyQueried(this Mock<IOrganizationService> service, string logicalName, Times times)
        {
            // This Moq version does not expose Times for checking a count, so replay the count on a stand-in and verify that.
            var counter = new Mock<IDisposable>();
            foreach (var invocation in service.Invocations.Where(invocation => IsQueryFor(invocation, logicalName)))
            {
                counter.Object.Dispose();
            }

            counter.Verify(value => value.Dispose(), times);

            // Marks the queries as verified, so that VerifyNoOtherCalls does not report them.
            service.Verify(value => value.Execute(It.Is<OrganizationRequest>(request => IsFor(request, logicalName))), Times.AtMost(int.MaxValue));
            service.Verify(value => value.RetrieveMultiple(It.Is<QueryBase>(query => IsFor(query, logicalName))), Times.AtMost(int.MaxValue));
        }

        // Counts all queries sent, whichever table they were for.
        public static void VerifyQueriedAny(this Mock<IOrganizationService> service, Times times)
        {
            service.Verify(value => value.Execute(It.IsAny<RetrieveMultipleRequest>()), times);
        }

        private static bool IsFor(OrganizationRequest request, string logicalName)
        {
            return request is RetrieveMultipleRequest retrieve && IsFor(retrieve.Query, logicalName);
        }

        private static bool IsFor(QueryBase query, string logicalName)
        {
            return query is QueryExpression expression && expression.EntityName == logicalName;
        }

        private static bool IsEnvironmentVariableQuery(OrganizationRequest request, string schemaName)
        {
            return request is RetrieveMultipleRequest retrieve && IsEnvironmentVariableQuery(retrieve.Query, schemaName);
        }

        private static bool IsEnvironmentVariableQuery(QueryBase query, string schemaName)
        {
            return query is QueryExpression expression
                && expression.EntityName == EnvironmentVariableDefinition.EntityLogicalName
                && expression.Criteria.Conditions.Any(condition =>
                    condition.AttributeName == EnvironmentVariableDefinition.Fields.SchemaName
                    && condition.Values.Count == 1
                    && string.Equals(condition.Values[0] as string, schemaName, StringComparison.Ordinal));
        }

        private static bool IsQueryFor(IInvocation invocation, string logicalName)
        {
            switch (invocation.Method.Name)
            {
                case nameof(IOrganizationService.Execute):
                    return IsFor((OrganizationRequest)invocation.Arguments[0], logicalName);
                case nameof(IOrganizationService.RetrieveMultiple):
                    return IsFor((QueryBase)invocation.Arguments[0], logicalName);
                default:
                    return false;
            }
        }
    }
}
