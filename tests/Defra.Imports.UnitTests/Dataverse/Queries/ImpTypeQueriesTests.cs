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

    public sealed class ImpTypeQueriesTests
    {
        private readonly Guid impTypeId = Guid.NewGuid();
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;
        private readonly ImpTypeQueries queries;

        public ImpTypeQueriesTests()
        {
            this.context = new ImportsContext(this.service.Object);
            this.queries = new ImpTypeQueries(this.context);
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImpTypeQueries(null));
        }

        [Fact]
        public void Constructor_Context_StopsTrackingBecauseTheQueriesAreReadOnly()
        {
            Assert.Equal(MergeOption.NoTracking, this.context.MergeOption);
        }

        [Fact]
        public void FindImpTypeId_MatchingImpType_ReturnsItsIdentifier()
        {
            this.service.ReturnsRecords(defraimp_imptype.EntityLogicalName, new defraimp_imptype { Id = this.impTypeId });

            Assert.Equal(this.impTypeId, this.queries.FindImpTypeId("CVEDA"));
        }

        [Fact]
        public void FindImpTypeId_NoMatchingImpType_ReturnsNull()
        {
            this.service.ReturnsRecords(defraimp_imptype.EntityLogicalName);

            Assert.Null(this.queries.FindImpTypeId("CVEDA"));
        }

        [Fact]
        public void FindImpTypeId_Code_QueriesTheImpTypesByCodeForOnlyTheirIdentifier()
        {
            var recorded = this.service.ReturnsRecords(defraimp_imptype.EntityLogicalName, new defraimp_imptype { Id = this.impTypeId });

            this.queries.FindImpTypeId("CVEDA");

            var query = Assert.Single(recorded);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_imptype.Fields.defraimp_code, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("CVEDA", Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Equal(new[] { defraimp_imptype.Fields.defraimp_imptypeId }, query.ColumnSet.Columns);
        }
    }
}
