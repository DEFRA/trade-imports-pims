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

    public sealed class CountryOfTransitLinkQueriesTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly CountryOfTransitLinkQueries queries;

        public CountryOfTransitLinkQueriesTests()
        {
            this.queries = new CountryOfTransitLinkQueries(this.service.Object);
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountryOfTransitLinkQueries(null));
        }

        [Fact]
        public void GetCountryIdsOfImportRecord_QueriesTheLinksOfTheImportRecord()
        {
            var importRecordId = Guid.NewGuid();
            var sent = this.service.ReturnsRecords(defraimp_importapplication_defra_country.EntityLogicalName);

            this.queries.GetCountryIdsOfImportRecord(importRecordId);

            var query = Assert.Single(sent);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal("defraimp_importapplicationid", condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(importRecordId, Assert.Single(condition.Values));
            Assert.Equal(new[] { "defra_countryid" }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void GetCountryIdsOfImportRecord_ReturnsTheCountryOfEachLinkInOrder()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            this.service.ReturnsRecords(
                defraimp_importapplication_defra_country.EntityLogicalName,
                Link(defraimp_importapplication_defra_country.EntityLogicalName, first),
                Link(defraimp_importapplication_defra_country.EntityLogicalName, second));

            var ids = this.queries.GetCountryIdsOfImportRecord(Guid.NewGuid());

            Assert.Equal(new[] { first, second }, ids);
        }

        [Fact]
        public void GetCountryIdsOfNotification_QueriesTheLinksOfTheNotification()
        {
            var notificationId = Guid.NewGuid();
            var sent = this.service.ReturnsRecords(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName);

            this.queries.GetCountryIdsOfNotification(notificationId);

            var query = Assert.Single(sent);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal("defraimp_importernotificationid", condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(notificationId, Assert.Single(condition.Values));
            Assert.Equal(new[] { "defra_countryid" }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void GetCountryIdsOfNotification_ReturnsTheCountryOfEachLinkInOrder()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            this.service.ReturnsRecords(
                defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName,
                Link(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName, first),
                Link(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName, second));

            var ids = this.queries.GetCountryIdsOfNotification(Guid.NewGuid());

            Assert.Equal(new[] { first, second }, ids);
        }

        private static Entity Link(string table, Guid countryId)
        {
            var link = new Entity(table, Guid.NewGuid());
            link["defra_countryid"] = countryId;
            return link;
        }
    }
}
