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

    public sealed class ReplacementQueriesTests
    {
        private readonly Guid recordId = Guid.NewGuid();
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;
        private readonly ReplacementQueries queries;

        public ReplacementQueriesTests()
        {
            this.context = new ImportsContext(this.service.Object);
            this.queries = new ReplacementQueries(this.context);
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ReplacementQueries(null));
        }

        [Fact]
        public void Constructor_Context_StopsTrackingBecauseTheQueriesAreReadOnly()
        {
            Assert.Equal(MergeOption.NoTracking, this.context.MergeOption);
        }

        [Fact]
        public void FindIdByName_MatchingItahc_ReturnsItsIdentifier()
        {
            this.service.ReturnsRecords(defraimp_itahc.EntityLogicalName, new defraimp_itahc { Id = this.recordId });

            Assert.Equal(this.recordId, this.queries.FindIdByName(defraimp_itahc.EntityLogicalName, "REF-1"));
        }

        [Fact]
        public void FindIdByName_MatchingDocom_ReturnsItsIdentifier()
        {
            this.service.ReturnsRecords(defraimp_docom.EntityLogicalName, new defraimp_docom { Id = this.recordId });

            Assert.Equal(this.recordId, this.queries.FindIdByName(defraimp_docom.EntityLogicalName, "REF-1"));
        }

        [Fact]
        public void FindIdByName_NoMatch_ReturnsNull()
        {
            this.service.ReturnsRecords(defraimp_itahc.EntityLogicalName);

            Assert.Null(this.queries.FindIdByName(defraimp_itahc.EntityLogicalName, "REF-1"));
        }

        [Theory]
        [InlineData(defraimp_itahc.EntityLogicalName, defraimp_itahc.Fields.defraimp_itahcId)]
        [InlineData(defraimp_docom.EntityLogicalName, defraimp_docom.Fields.defraimp_docomId)]
        public void FindIdByName_Name_QueriesTheTableByNameForOnlyTheIdentifier(string logicalName, string idColumn)
        {
            var recorded = this.service.ReturnsRecords(logicalName);

            this.queries.FindIdByName(logicalName, "REF-1");

            var query = Assert.Single(recorded);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal("defraimp_name", condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("REF-1", Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Equal(new[] { idColumn }, query.ColumnSet.Columns);
        }

        [Fact]
        public void FindIdByName_UnsupportedTable_ThrowsWithoutReading()
        {
            Assert.Throws<ArgumentException>(() => this.queries.FindIdByName("account", "REF-1"));
            this.service.VerifyNoOtherCalls();
        }
    }
}
