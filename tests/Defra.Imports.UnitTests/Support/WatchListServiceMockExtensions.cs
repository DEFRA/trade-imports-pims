namespace Defra.Imports.UnitTests.Support
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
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
