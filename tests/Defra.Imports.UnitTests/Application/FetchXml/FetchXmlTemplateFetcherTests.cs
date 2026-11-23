namespace Defra.Imports.UnitTests.Application.FetchXml
{
    using System;
    using System.Collections.Generic;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.UnitTests.Workflows.FetchXml;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The full set of template cases for the logic that the two FetchXML activities share. They were written through
    // CountRecordsByFetchXml and run against the legacy code before the migration, and were moved here once the
    // migrated activity passed them. The names are kept, with Fetch for Invoke because the service is called directly.
    public sealed class FetchXmlTemplateFetcherTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly Guid primaryId = Guid.NewGuid();
        private readonly FetchXmlDataverse dataverse;
        private readonly FetchXmlTemplateFetcher fetcher;

        public FetchXmlTemplateFetcherTests()
        {
            this.dataverse = new FetchXmlDataverse(this.service);
            this.fetcher = new FetchXmlTemplateFetcher(this.service.Object, Mock.Of<ILogWriter>());
        }

        public static IEnumerable<object[]> PlaceholderValues()
        {
            var id = new Guid("11111111-2222-3333-4444-555555555555");
            yield return new object[] { "a string value", "a string value" };
            yield return new object[] { 42, "42" };
            yield return new object[] { new EntityReference("account", id), "{11111111-2222-3333-4444-555555555555}" };
            yield return new object[] { id, "{11111111-2222-3333-4444-555555555555}" };
            yield return new object[] { new OptionSetValue(7), "7" };
            yield return new object[] { new Money(12.5m), "12.5" };
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new FetchXmlTemplateFetcher(null, Mock.Of<ILogWriter>()));
        }

        [Fact]
        public void Constructor_NullLogWriter_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new FetchXmlTemplateFetcher(this.service.Object, null));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Fetch_NoTemplate_FailsAndCallsNothing(string template)
        {
            Assert.Throws<ArgumentException>(() => this.fetcher.Fetch(template, this.PrimaryEntity()));

            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Fetch_NoPrimaryEntity_FailsAndCallsNothing()
        {
            Assert.Throws<ArgumentNullException>(() => this.fetcher.Fetch("<fetch />", null));

            this.service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Fetch_Template_ReturnsTheRecordsFoundInOrder()
        {
            var first = new Entity("defraimp_importapplication", Guid.NewGuid());
            var second = new Entity("defraimp_importapplication", Guid.NewGuid());
            this.dataverse.WithResults(first, second);

            var records = this.fetcher.Fetch("<fetch />", this.PrimaryEntity());

            Assert.Equal(new[] { first, second }, records);
        }

        [Fact]
        public void Fetch_NoPlaceholders_DoesNotReadThePrimaryRecord()
        {
            this.dataverse.WithResults();

            this.fetcher.Fetch("<condition attribute='x' operator='eq' value='{" + Guid.Empty + "}' />", this.PrimaryEntity());

            Assert.Empty(this.dataverse.Retrieves);
            Assert.Contains("value='{" + Guid.Empty + "}'", Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Fetch_FieldPlaceholder_ReadsThePrimaryRecordColumnsAndSubstitutesTheValueBeforeTheFetch()
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_name"] = "IMP-001" })
                .WithResults();

            this.fetcher.Fetch("<filter><condition attribute='defraimp_ref' operator='eq' value='{{defraimp_name}}' /></filter>", this.PrimaryEntity());

            var retrieve = Assert.Single(this.dataverse.Retrieves);
            Assert.Equal("defraimp_importapplication", retrieve.EntityName);
            Assert.Equal(this.primaryId, retrieve.Id);
            Assert.Equal(new[] { "defraimp_name" }, retrieve.Columns);
            Assert.Equal(new[] { "Retrieve", "RetrieveMultiple" }, this.dataverse.Calls);
            Assert.Contains("<filter><condition attribute='defraimp_ref' operator='eq' value='IMP-001' /></filter>", Assert.Single(this.dataverse.FetchXml));
        }

        [Theory]
        [MemberData(nameof(PlaceholderValues))]
        public void Fetch_FieldPlaceholder_IsReplacedByTheValueInTheFormatTheFetchNeeds(object value, string expected)
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_value"] = value })
                .WithResults();

            this.fetcher.Fetch("<condition attribute='a' operator='eq' value='{{defraimp_value}}' />", this.PrimaryEntity());

            Assert.Contains("value='" + expected + "'", Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Fetch_SeveralPlaceholders_AreAllReplacedInPlaceAndTheColumnsAreAllRead()
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_first"] = "one", ["defraimp_second"] = "twenty-two" })
                .WithResults();

            this.fetcher.Fetch("<filter><a v='{{defraimp_first}}' /><b v='{{defraimp_second}}' /><c v='{{defraimp_first}}' /></filter>", this.PrimaryEntity());

            Assert.Contains("<filter><a v='one' /><b v='twenty-two' /><c v='one' /></filter>", Assert.Single(this.dataverse.FetchXml));
            var columns = Assert.Single(this.dataverse.Retrieves).Columns;
            Assert.Contains("defraimp_first", columns);
            Assert.Contains("defraimp_second", columns);
        }

        [Fact]
        public void Fetch_PlaceholderInTheLinkEntities_IsReplacedToo()
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_name"] = "IMP-001" })
                .WithResults();

            this.fetcher.Fetch("<filter /><link-entity name='a'><filter><condition attribute='n' operator='eq' value='{{defraimp_name}}' /></filter></link-entity>", this.PrimaryEntity());

            Assert.Contains("value='IMP-001'", Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Fetch_ReadOfThePrimaryRecordFails_TheFailureReachesTheCallerAndNothingIsFetched()
        {
            var failure = new SimulatedFailureException("The retrieve failed.");
            this.dataverse.WithFailingPrimaryRecord(failure).WithResults();

            var exception = Assert.ThrowsAny<Exception>(() => this.fetcher.Fetch("<c v='{{defraimp_name}}' />", this.PrimaryEntity()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, failure));
            Assert.Empty(this.dataverse.FetchXml);
        }

        private EntityReference PrimaryEntity()
        {
            return new EntityReference("defraimp_importapplication", this.primaryId);
        }
    }
}
