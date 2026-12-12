namespace Defra.Imports.UnitTests.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    public sealed class ImporterNotificationMessageQueriesTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImporterNotificationMessageQueries queries;

        public ImporterNotificationMessageQueriesTests()
        {
            this.queries = new ImporterNotificationMessageQueries(this.service.Object);
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImporterNotificationMessageQueries(null));
        }

        [Fact]
        public void FindByName_MatchingNotifications_ReturnsTheFirst()
        {
            var first = new defraimp_ImporterNotification { Id = Guid.NewGuid(), defraimp_AggregateVersion = 4 };
            var second = new defraimp_ImporterNotification { Id = Guid.NewGuid() };
            var sent = this.service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName, first, second);

            var result = this.queries.FindByName("INS-1");

            Assert.Equal(first.Id, result.Id);
            Assert.Equal(4, result.defraimp_AggregateVersion);
            var query = Assert.Single(sent);
            var condition = Assert.Single(query.Criteria.Conditions);
            Assert.Equal(defraimp_ImporterNotification.Fields.defraimp_Name, condition.AttributeName);
            Assert.Equal("INS-1", Assert.Single(condition.Values));
            Assert.Equal(
                new[]
                {
                    defraimp_ImporterNotification.Fields.defraimp_Name,
                    defraimp_ImporterNotification.Fields.defraimp_AggregateVersion,
                    defraimp_ImporterNotification.Fields.defraimp_lastupdated,
                },
                query.ColumnSet.Columns);
        }

        [Fact]
        public void FindByName_NoMatch_ReturnsNull()
        {
            this.service.ReturnsRecords(defraimp_ImporterNotification.EntityLogicalName);

            Assert.Null(this.queries.FindByName("INS-1"));
        }

        [Fact]
        public void FindCountriesByIsoCodes_Codes_AsksForEachInOneOrFilter()
        {
            var france = new defra_country { Id = Guid.NewGuid(), defra_isocodealpha2 = "FR" };
            var sent = this.service.ReturnsRecords(defra_country.EntityLogicalName, france);

            var result = this.queries.FindCountriesByIsoCodes(new[] { "GB", "FR" });

            Assert.Equal(france.Id, Assert.Single(result).Id);
            var query = Assert.Single(sent);
            Assert.Equal(LogicalOperator.Or, query.Criteria.FilterOperator);
            Assert.Equal(new[] { "GB", "FR" }, query.Criteria.Conditions.Select(condition => (string)condition.Values.Single()));
            Assert.All(query.Criteria.Conditions, condition =>
            {
                Assert.Equal(defra_country.Fields.defra_isocodealpha2, condition.AttributeName);
                Assert.Equal(ConditionOperator.Equal, condition.Operator);
            });
            Assert.Equal(
                new[] { defra_country.Fields.defra_countryId, defra_country.Fields.defra_isocodealpha2, defra_country.Fields.defra_name },
                query.ColumnSet.Columns);
        }

        [Fact]
        public void FindCountriesByIsoCodes_NullCodes_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => this.queries.FindCountriesByIsoCodes(null));
        }

        [Fact]
        public void FindTeam_MatchingTeam_ReturnsItAskingForOnlyItsIdentifier()
        {
            var teamId = Guid.NewGuid();
            var sent = this.service.ReturnsRecords(Team.EntityLogicalName, new Team { Id = teamId });

            var result = this.queries.FindTeam(teamId);

            Assert.Equal(teamId, result.Id);
            var query = Assert.Single(sent);
            Assert.Equal(1, query.TopCount);
            Assert.Equal(new[] { Team.Fields.TeamId }, query.ColumnSet.Columns);
            var condition = Assert.Single(query.Criteria.Conditions);
            Assert.Equal(Team.Fields.TeamId, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(teamId, Assert.Single(condition.Values));
        }

        [Fact]
        public void FindTeam_NoMatch_ReturnsNull()
        {
            this.service.ReturnsRecords(Team.EntityLogicalName);

            Assert.Null(this.queries.FindTeam(Guid.NewGuid()));
        }

        [Fact]
        public void GetCommodityComplementIds_Notification_ReturnsTheIdentifiersOfItsComplements()
        {
            var notificationId = Guid.NewGuid();
            var first = new defraimp_commoditycomplement { Id = Guid.NewGuid() };
            var second = new defraimp_commoditycomplement { Id = Guid.NewGuid() };
            var sent = this.service.ReturnsRecords(defraimp_commoditycomplement.EntityLogicalName, first, second);

            var result = this.queries.GetCommodityComplementIds(notificationId);

            Assert.Equal(new[] { first.Id, second.Id }, result);
            var query = Assert.Single(sent);
            var condition = Assert.Single(query.Criteria.Conditions);
            Assert.Equal(defraimp_commoditycomplement.Fields.defraimp_ImporterNotificationId, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(notificationId, Assert.Single(condition.Values));
            Assert.Empty(query.ColumnSet.Columns);
        }
    }
}
