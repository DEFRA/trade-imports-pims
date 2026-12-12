namespace Defra.Imports.UnitTests.Dataverse.Queries
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Dataverse.Queries;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;

    public sealed class EnvironmentVariableQueriesTests
    {
        private const string SchemaName = "defraimp_Example";

        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly EnvironmentVariableQueries queries;

        public EnvironmentVariableQueriesTests()
        {
            this.queries = new EnvironmentVariableQueries(this.service.Object);
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new EnvironmentVariableQueries(null));
        }

        [Fact]
        public void GetValue_Variable_AsksForTheDefinitionAndItsOverrideInOneQuery()
        {
            var sent = this.service.ReturnsEnvironmentVariable(SchemaName, "default");

            this.queries.GetValue(SchemaName);

            var query = Assert.Single(sent);
            Assert.Equal(EnvironmentVariableDefinition.EntityLogicalName, query.EntityName);
            var condition = Assert.Single(query.Criteria.Conditions);
            Assert.Equal(EnvironmentVariableDefinition.Fields.SchemaName, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal(SchemaName, Assert.Single(condition.Values));
            Assert.Equal(new[] { EnvironmentVariableDefinition.Fields.DefaultValue }, query.ColumnSet.Columns);

            var link = Assert.Single(query.LinkEntities);
            Assert.Equal(JoinOperator.LeftOuter, link.JoinOperator);
            Assert.Equal(EnvironmentVariableDefinition.EntityLogicalName, link.LinkFromEntityName);
            Assert.Equal(EnvironmentVariableDefinition.Fields.EnvironmentVariableDefinitionId, link.LinkFromAttributeName);
            Assert.Equal(EnvironmentVariableValue.EntityLogicalName, link.LinkToEntityName);
            Assert.Equal(EnvironmentVariableValue.Fields.EnvironmentVariableDefinitionId, link.LinkToAttributeName);
            Assert.Equal("envvarvalue", link.EntityAlias);
            Assert.Equal(new[] { EnvironmentVariableValue.Fields.Value }, link.Columns.Columns);
        }

        [Fact]
        public void GetValue_NoDefinition_ReturnsNull()
        {
            this.service.ReturnsEnvironmentVariable(SchemaName, null);

            Assert.Null(this.queries.GetValue(SchemaName));
        }

        [Fact]
        public void GetValue_NoOverride_ReturnsTheDefaultValue()
        {
            this.service.ReturnsEnvironmentVariable(SchemaName, "default");

            Assert.Equal("default", this.queries.GetValue(SchemaName));
        }

        [Fact]
        public void GetValue_Override_ReturnsTheOverrideInPreferenceToTheDefaultValue()
        {
            this.service.ReturnsEnvironmentVariable(SchemaName, "default", "override");

            Assert.Equal("override", this.queries.GetValue(SchemaName));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void GetValue_BlankOverride_ReturnsTheDefaultValue(string overrideValue)
        {
            this.service.ReturnsEnvironmentVariable(SchemaName, "default", overrideValue);

            Assert.Equal("default", this.queries.GetValue(SchemaName));
        }

        [Fact]
        public void GetValue_BlankOverrideAndBlankDefault_ReturnsTheBlankDefaultValue()
        {
            this.service.ReturnsEnvironmentVariable(SchemaName, string.Empty, " ");

            Assert.Equal(string.Empty, this.queries.GetValue(SchemaName));
        }
    }
}
