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

    public sealed class PostcodeRegionQueriesTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;
        private readonly PostcodeRegionQueries queries;

        public PostcodeRegionQueriesTests()
        {
            this.context = new ImportsContext(this.service.Object);
            this.queries = new PostcodeRegionQueries(this.context);
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PostcodeRegionQueries(null));
        }

        [Fact]
        public void Constructor_Context_StopsTrackingBecauseTheQueriesAreReadOnly()
        {
            Assert.Equal(MergeOption.NoTracking, this.context.MergeOption);
        }

        [Fact]
        public void TryFindDevolvedOffice_MatchingRegion_ReturnsTrueAndItsDevolvedOffice()
        {
            var office = new EntityReference("team", Guid.NewGuid());
            this.service.ReturnsRecords(defraimp_postcoderegion.EntityLogicalName, new defraimp_postcoderegion { Id = Guid.NewGuid(), defraimp_DevolvedOffice = office });

            var found = this.queries.TryFindDevolvedOffice("sy22", out var devolvedOffice);

            Assert.True(found);
            Assert.Equal(office.Id, devolvedOffice.Id);
        }

        [Fact]
        public void TryFindDevolvedOffice_RegionWithNoDevolvedOffice_ReturnsTrueAndNull()
        {
            this.service.ReturnsRecords(defraimp_postcoderegion.EntityLogicalName, new defraimp_postcoderegion { Id = Guid.NewGuid() });

            var found = this.queries.TryFindDevolvedOffice("sy22", out var devolvedOffice);

            Assert.True(found);
            Assert.Null(devolvedOffice);
        }

        [Fact]
        public void TryFindDevolvedOffice_NoMatchingRegion_ReturnsFalseAndNull()
        {
            this.service.ReturnsRecords(defraimp_postcoderegion.EntityLogicalName);

            var found = this.queries.TryFindDevolvedOffice("sy22", out var devolvedOffice);

            Assert.False(found);
            Assert.Null(devolvedOffice);
        }

        [Fact]
        public void TryFindDevolvedOffice_Prefix_QueriesThePostcodeRegionsByPrefixWithEqualityForTheDevolvedOffice()
        {
            var recorded = this.service.ReturnsRecords(defraimp_postcoderegion.EntityLogicalName, new defraimp_postcoderegion { Id = Guid.NewGuid() });

            this.queries.TryFindDevolvedOffice("sy22", out _);

            var query = Assert.Single(recorded);
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraimp_postcoderegion.Fields.defraimp_postcodeprefix, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("sy22", Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Contains(defraimp_postcoderegion.Fields.defraimp_DevolvedOffice, query.ColumnSet.Columns);
        }
    }
}
