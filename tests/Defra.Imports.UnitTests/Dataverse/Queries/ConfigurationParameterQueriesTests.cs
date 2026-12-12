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

    public sealed class ConfigurationParameterQueriesTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly ConfigurationParameterQueries queries;

        public ConfigurationParameterQueriesTests()
        {
            this.queries = new ConfigurationParameterQueries(new ImportsContext(this.service.Object));
        }

        [Fact]
        public void Constructor_NullContext_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ConfigurationParameterQueries(null));
        }

        [Fact]
        public void GetConfigurationParameterValue_ExistingParameter_ReturnsItsValue()
        {
            this.service.ReturnsRecords(
                defraexp_configurationparameter.EntityLogicalName,
                new defraexp_configurationparameter { defraexp_Value = "42" });

            Assert.Equal("42", this.queries.GetConfigurationParameterValue("KEY"));
        }

        [Fact]
        public void GetConfigurationParameterValue_ExistingParameter_FiltersByKeyAndRetrievesOnlyTheValue()
        {
            var recorded = this.service.ReturnsRecords(
                defraexp_configurationparameter.EntityLogicalName,
                new defraexp_configurationparameter { defraexp_Value = "42" });

            this.queries.GetConfigurationParameterValue("KEY");

            var query = Assert.Single(recorded);
            Assert.True(query.UsesOnlyAndFilters());
            var condition = Assert.Single(query.GetAllConditions());
            Assert.Equal(defraexp_configurationparameter.Fields.defraexp_Key, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("KEY", Assert.Single(condition.Values));
            Assert.False(query.ColumnSet.AllColumns);
            Assert.Equal(new[] { defraexp_configurationparameter.Fields.defraexp_Value }, query.ColumnSet.Columns.ToArray());
        }

        [Fact]
        public void GetConfigurationParameterValue_ParameterWithoutAValue_ReturnsNull()
        {
            this.service.ReturnsRecords(defraexp_configurationparameter.EntityLogicalName, new defraexp_configurationparameter());

            Assert.Null(this.queries.GetConfigurationParameterValue("KEY"));
        }

        [Fact]
        public void GetConfigurationParameterValue_NoMatchingParameter_ReturnsNull()
        {
            this.service.ReturnsRecords(defraexp_configurationparameter.EntityLogicalName);

            Assert.Null(this.queries.GetConfigurationParameterValue("KEY"));
        }
    }
}
