namespace Defra.Imports.UnitTests.Dataverse.Queries
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Client;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    public sealed class ImportRiskLevelQueriesTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;
        private readonly ImportRiskLevelQueries queries;

        public ImportRiskLevelQueriesTests()
        {
            this.context = new ImportsContext(this.service.Object);
            this.queries = new ImportRiskLevelQueries(this.context);
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImportRiskLevelQueries(null));
        }

        [Fact]
        public void Constructor_Context_StopsTrackingBecauseTheQueriesAreReadOnly()
        {
            Assert.Equal(MergeOption.NoTracking, this.context.MergeOption);
        }

        [Fact]
        public void FindByName_MatchingRiskLevel_ReturnsItsIdentifier()
        {
            var id = Guid.NewGuid();
            this.service.ReturnsRecords(defraimp_importrisklevel.EntityLogicalName, new defraimp_importrisklevel { Id = id, defraimp_name = "P1" });

            var found = this.queries.FindByName("P1");

            Assert.Equal(id, found.Id);
        }

        [Fact]
        public void FindByName_NoMatchingRiskLevel_ReturnsNull()
        {
            this.service.ReturnsRecords(defraimp_importrisklevel.EntityLogicalName);

            Assert.Null(this.queries.FindByName("P1"));
        }

        [Fact]
        public void FindByName_Name_QueriesTheRiskLevelsByNameWithEquality()
        {
            var recorded = this.service.ReturnsRecords(defraimp_importrisklevel.EntityLogicalName);

            this.queries.FindByName("P1");

            var query = Assert.Single(recorded);
            Assert.True(query.UsesOnlyAndFilters());
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_importrisklevel.Fields.defraimp_name, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("P1", Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
        }
    }
}
