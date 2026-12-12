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

    public sealed class CountryOfTransitQueriesTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly CountryOfTransitQueries queries;

        public CountryOfTransitQueriesTests()
        {
            this.queries = new CountryOfTransitQueries(this.service.Object);
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountryOfTransitQueries(null));
        }

        [Fact]
        public void GetCountryIdsOfTransit_QueriesTheLinksOfTheNotification()
        {
            var notificationId = Guid.NewGuid();
            var sent = this.service.ReturnsRecords(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName);

            this.queries.GetCountryIdsOfTransit(notificationId);

            var query = Assert.Single(sent);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_ImporterNotification_CountriesofTransit.Fields.defraimp_importernotificationid, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(notificationId, Assert.Single(condition.Values));
            Assert.Equal(
                new[] { "defra_countryid", "defraimp_importernotificationid" },
                query.ColumnSet.Columns.OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void GetCountryIdsOfTransit_ReturnsTheCountryOfEachLink()
        {
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();
            var firstLink = new Entity(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName);
            firstLink[defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid] = first;
            var secondLink = new Entity(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName);
            secondLink[defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid] = second;
            this.service.ReturnsRecords(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName, firstLink, secondLink);

            var ids = this.queries.GetCountryIdsOfTransit(Guid.NewGuid());

            Assert.Equal(new[] { first, second }, ids);
        }

        [Fact]
        public void GetCountryIdsOfTransit_ReadsEarlyBoundLinksToo()
        {
            var country = Guid.NewGuid();
            var link = new defraimp_ImporterNotification_CountriesofTransit();
            link[defraimp_ImporterNotification_CountriesofTransit.Fields.defra_countryid] = country;
            this.service.ReturnsRecords(defraimp_ImporterNotification_CountriesofTransit.EntityLogicalName, link);

            Assert.Equal(new[] { country }, this.queries.GetCountryIdsOfTransit(Guid.NewGuid()));
        }

        [Fact]
        public void FindCountries_NullEntries_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => this.queries.FindCountries(null));
        }

        [Fact]
        public void FindCountries_QueriesTheCountryIdentifierWithAnyOfTheEntriesMatching()
        {
            var sent = this.service.ReturnsRecords(defra_country.EntityLogicalName);

            this.queries.FindCountries(new[] { "GB", "FR" });

            var query = Assert.Single(sent);
            Assert.Equal(new[] { defra_country.Fields.defra_countryId }, query.ColumnSet.Columns.ToArray());
            Assert.Equal(LogicalOperator.Or, query.Criteria.FilterOperator);
            Assert.Equal(2, query.Criteria.Conditions.Count);
        }

        [Theory]
        [InlineData("G", defra_country.Fields.defra_name)]
        [InlineData("GB", defra_country.Fields.defra_isocodealpha2)]
        [InlineData("GBR", defra_country.Fields.defra_isocodealpha3)]
        [InlineData("GBRX", defra_country.Fields.defra_name)]
        public void FindCountries_MatchesAnEntryByTheAttributeThatItsLengthSelects(string entry, string expectedAttribute)
        {
            var sent = this.service.ReturnsRecords(defra_country.EntityLogicalName);

            this.queries.FindCountries(new[] { entry });

            var condition = Assert.Single(Assert.Single(sent).Criteria.Conditions);
            Assert.Equal(expectedAttribute, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(entry, Assert.Single(condition.Values));
        }

        [Fact]
        public void FindCountries_TrimsEachEntryBeforeChoosingTheAttribute()
        {
            var sent = this.service.ReturnsRecords(defra_country.EntityLogicalName);

            this.queries.FindCountries(new[] { "  GB  " });

            var condition = Assert.Single(Assert.Single(sent).Criteria.Conditions);
            Assert.Equal(defra_country.Fields.defra_isocodealpha2, condition.AttributeName);
            Assert.Equal("GB", Assert.Single(condition.Values));
        }

        [Fact]
        public void FindCountries_ReturnsAReferenceToEachCountryFoundWithoutAName()
        {
            var id = Guid.NewGuid();
            this.service.ReturnsRecords(defra_country.EntityLogicalName, new defra_country { Id = id });

            var references = this.queries.FindCountries(new[] { "GB" });

            var reference = Assert.Single(references);
            Assert.Equal(defra_country.EntityLogicalName, reference.LogicalName);
            Assert.Equal(id, reference.Id);
            Assert.Null(reference.Name);
        }
    }
}
