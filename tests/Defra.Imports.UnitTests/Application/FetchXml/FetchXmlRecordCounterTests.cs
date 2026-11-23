namespace Defra.Imports.UnitTests.Application.FetchXml
{
    using System;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.UnitTests.Workflows.FetchXml;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The full set of count cases for the logic that the two FetchXML activities share. They were written through
    // CountRecordsByFetchXml and run against the legacy code before the migration, and were moved here once the
    // migrated activity passed them. The names are kept, with Count for Invoke because the service is called directly.
    public sealed class FetchXmlRecordCounterTests
    {
        private const string TableName = "defraimp_postimportcheck";
        private const string Conditions = "<condition attribute='statecode' operator='eq' value='0' />";

        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly EntityReference primaryEntity = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly FetchXmlDataverse dataverse;
        private readonly FetchXmlRecordCounter counter;

        public FetchXmlRecordCounterTests()
        {
            this.dataverse = new FetchXmlDataverse(this.service);
            var logWriter = Mock.Of<ILogWriter>();
            this.counter = new FetchXmlRecordCounter(new FetchXmlTemplateFetcher(this.service.Object, logWriter), logWriter);
        }

        [Fact]
        public void Constructor_NullFetcher_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new FetchXmlRecordCounter(null, Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Constructor_NullLogWriter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new FetchXmlRecordCounter(Mock.Of<IFetchXmlTemplateFetcher>(), null));
        }

        [Fact]
        public void Count_ValidInputs_SendsOneAggregateFetchAndReturnsItsCount()
        {
            this.dataverse.WithResults(CountResult(3));

            var count = this.counter.Count(TableName, Conditions, null, this.primaryEntity);

            var fetch = Assert.Single(this.dataverse.FetchXml);
            Assert.Equal(
                "<fetch aggregate='true'><entity name='" + TableName + "' >"
                + "<attribute name='statecode' alias='count' aggregate='count' />"
                + "<filter>" + Conditions + "</filter></entity></fetch>",
                fetch);
            Assert.Equal(3, count);
        }

        [Fact]
        public void Count_ValidInputs_ReadsOnlyAndWritesNothing()
        {
            this.dataverse.WithResults(CountResult(1));

            this.counter.Count(TableName, Conditions, null, this.primaryEntity);

            // The strict service rejects any other call, and the sole call is the fetch.
            Assert.Equal(new[] { "RetrieveMultiple" }, this.dataverse.Calls);
        }

        [Fact]
        public void Count_ZeroCount_ReturnsZero()
        {
            this.dataverse.WithResults(CountResult(0));

            var count = this.counter.Count(TableName, Conditions, null, this.primaryEntity);

            Assert.Equal(0, count);
        }

        [Fact]
        public void Count_CountOfAnotherIntegralType_IsConvertedToAnInteger()
        {
            this.dataverse.WithResults(CountResult(5L));

            var count = this.counter.Count(TableName, Conditions, null, this.primaryEntity);

            Assert.Equal(5, count);
        }

        [Fact]
        public void Count_SeveralRows_UsesTheFirst()
        {
            this.dataverse.WithResults(CountResult(4), CountResult(9));

            var count = this.counter.Count(TableName, Conditions, null, this.primaryEntity);

            Assert.Equal(4, count);
        }

        [Fact]
        public void Count_LinkEntities_AreAddedAfterTheFilter()
        {
            this.dataverse.WithResults(CountResult(2));
            const string links = "<link-entity name='account' from='accountid' to='defraimp_accountid' />";

            this.counter.Count(TableName, Conditions, links, this.primaryEntity);

            Assert.Equal(
                "<fetch aggregate='true'><entity name='" + TableName + "' >"
                + "<attribute name='statecode' alias='count' aggregate='count' />"
                + "<filter>" + Conditions + "</filter>" + links + "</entity></fetch>",
                Assert.Single(this.dataverse.FetchXml));
        }

        private static Entity CountResult(object count)
        {
            return new Entity(TableName) { ["count"] = new AliasedValue(TableName, "statecode", count) };
        }
    }
}
