namespace Defra.Imports.UnitTests.Dataverse.Queries
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Client;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    public sealed class CountryCommodityRiskLevelQueriesTests
    {
        private static readonly string Table = defraimp_importcountrycommodityrisklevel.EntityLogicalName;

        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ImportsContext context;
        private readonly CountryCommodityRiskLevelQueries queries;

        public CountryCommodityRiskLevelQueriesTests()
        {
            this.context = new ImportsContext(this.service.Object);
            this.queries = new CountryCommodityRiskLevelQueries(this.context);
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new CountryCommodityRiskLevelQueries(null));
        }

        [Fact]
        public void Constructor_Context_StopsTrackingBecauseTheQueriesAreReadOnly()
        {
            Assert.Equal(MergeOption.NoTracking, this.context.MergeOption);
        }

        [Fact]
        public void Find_RegistrationWithARiskLevel_ReturnsTheRiskLevel()
        {
            var riskLevel = new EntityReference(defraimp_importrisklevel.EntityLogicalName, Guid.NewGuid());
            this.service.ReturnsRecords(Table, new defraimp_importcountrycommodityrisklevel { Id = Guid.NewGuid(), defraimp_importrisklevelid = riskLevel });

            var found = this.queries.Find(Guid.NewGuid(), Guid.NewGuid());

            Assert.Equal(riskLevel.Id, found.defraimp_importrisklevelid.Id);
        }

        [Fact]
        public void Find_RegistrationWithoutARiskLevel_ReturnsARecordWithNoRiskLevel()
        {
            this.service.ReturnsRecords(Table, new defraimp_importcountrycommodityrisklevel { Id = Guid.NewGuid() });

            var found = this.queries.Find(Guid.NewGuid(), Guid.NewGuid());

            Assert.NotNull(found);
            Assert.Null(found.defraimp_importrisklevelid);
        }

        [Fact]
        public void Find_NoRegistration_ReturnsNull()
        {
            this.service.ReturnsRecords(Table);

            Assert.Null(this.queries.Find(Guid.NewGuid(), Guid.NewGuid()));
        }

        [Fact]
        public void Find_CountryAndCommodityType_QueriesTheRiskLevelColumnFilteredOnBothWithEquality()
        {
            var countryId = Guid.NewGuid();
            var commodityTypeId = Guid.NewGuid();
            var recorded = this.service.ReturnsRecords(Table);

            this.queries.Find(countryId, commodityTypeId);

            var query = Assert.Single(recorded);
            Assert.Equal(new[] { defraimp_importcountrycommodityrisklevel.Fields.defraimp_importrisklevelid }, query.ColumnSet.Columns);
            Assert.False(query.ColumnSet.AllColumns);
            Assert.True(query.UsesOnlyAndFilters());
            var conditions = query.GetAllConditions();
            Assert.Equal(2, conditions.Count);
            Assert.All(conditions, condition => Assert.Equal(ConditionOperator.Equal, condition.Operator));
            Assert.Equal(
                countryId,
                Assert.Single(conditions.Single(condition => condition.AttributeName == defraimp_importcountrycommodityrisklevel.Fields.defraimp_countryid).Values));
            Assert.Equal(
                commodityTypeId,
                Assert.Single(conditions.Single(condition => condition.AttributeName == defraimp_importcountrycommodityrisklevel.Fields.defraimp_commoditytypeid).Values));
        }
    }
}
