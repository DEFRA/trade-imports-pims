namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.ServiceModel;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.ImportApplication;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // Characterises the activity through WorkflowInvoker against a strict service, so that the same cases run before and
    // after its migration. The activity retrieves the import application, looks up the risk level that is registered for
    // its country of origin and commodity type, and updates the application with that risk level and a status.
    public sealed class AutomatedRiskLevelAssignmentActivityTests : WorkflowActivityTestBase<AutomatedRiskLevelAssignment>
    {
        private const string ImportApplicationInput = "ImportApplication";
        private const string RiskLevelAttribute = "defraimp_importrisklevelid";
        private const string StatusAttribute = "defraimp_importrisklevelstatus";

        private static readonly string ApplicationTable = defraimp_importapplication.EntityLogicalName;
        private static readonly string RiskTable = defraimp_importcountrycommodityrisklevel.EntityLogicalName;

        private readonly Guid applicationId = Guid.NewGuid();
        private readonly Guid countryId = Guid.NewGuid();
        private readonly Guid commodityTypeId = Guid.NewGuid();
        private readonly Guid riskLevelId = Guid.NewGuid();
        private readonly IList<Entity> updates = new List<Entity>();
        private readonly IList<ColumnSet> retrievedColumns = new List<ColumnSet>();
        private IList<QueryExpression> riskQueries;

        public AutomatedRiskLevelAssignmentActivityTests()
        {
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Callback<Entity>(entity => this.updates.Add(entity));
        }

        [Fact]
        public void Activity_ImportApplicationInput_IsARequiredImportApplicationReference()
        {
            var property = typeof(AutomatedRiskLevelAssignment).GetProperty(ImportApplicationInput);

            Assert.Equal(typeof(InArgument<EntityReference>), property.PropertyType);
            Assert.Equal("Import Application", property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(ApplicationTable, property.GetCustomAttribute<ReferenceTargetAttribute>().EntityName);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheImportApplicationArgumentAndNoOutputs()
        {
            var arguments = typeof(AutomatedRiskLevelAssignment)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .ToList();

            Assert.Equal(new[] { ImportApplicationInput }, arguments.Select(property => property.Name));
            Assert.DoesNotContain(arguments, property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Activity_Registration_KeepsTheClassNameAndNamespace()
        {
            Assert.Equal("Defra.Imports.Workflows.ImportApplication.AutomatedRiskLevelAssignment", typeof(AutomatedRiskLevelAssignment).FullName);
        }

        [Fact]
        public void Invoke_InputLeftOut_FailsAndCallsNothing()
        {
            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(new Dictionary<string, object>());
        }

        [Fact]
        public void Invoke_InputIsNull_FailsAndCallsNothing()
        {
            // The workflow runtime rejects a null value for a required reference argument itself, with a
            // NullReferenceException, before the activity runs.
            this.AssertInvokeFailsWithoutCallingService<NullReferenceException>(ImportApplicationInput, null);
        }

        [Fact]
        public void Invoke_CountryAndCommodityWithARiskLevel_UpdatesTheApplicationWithTheRiskLevelAndTheAutomaticStatus()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            var update = Assert.Single(this.updates);
            Assert.Equal(ApplicationTable, update.LogicalName);
            Assert.Equal(this.applicationId, update.Id);
            var risk = update.GetAttributeValue<EntityReference>(RiskLevelAttribute);
            Assert.Equal(defraimp_importrisklevel.EntityLogicalName, risk.LogicalName);
            Assert.Equal(this.riskLevelId, risk.Id);
            Assert.Equal(defraimp_importapplication_defraimp_importrisklevelstatus.AutomaticallyRiskAssessed, StatusOf(update));
        }

        [Fact]
        public void Invoke_AnyOutcome_UpdatesOnlyTheRiskLevelAndItsStatus()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            // In particular the manual post-import check decision is never set, and so never cleared.
            var update = Assert.Single(this.updates);
            Assert.Equal(
                new[] { RiskLevelAttribute, StatusAttribute },
                ChangedAttributes(update).OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void Invoke_CountryAndCommodityWithARiskLevel_UpdatesTheApplicationOnceAfterReadingItAndTheRiskLevel()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(
                new[] { "Retrieve:" + ApplicationTable, "Query:" + RiskTable, "Update:" + ApplicationTable },
                this.Events());
        }

        [Fact]
        public void Invoke_AnyOutcome_UsesTheServiceOfTheExecutingUser()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.AtLeastOnce());
            this.Runtime.Factory.VerifyNoOtherCalls();
        }

        [Fact]
        public void Invoke_AnyOutcome_ReturnsNoOutputs()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            var output = this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Empty(output);
        }

        [Fact]
        public void Invoke_AnyOutcome_RetrievesTheApplicationWithItsCountryAndCommodityOnly()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            var columns = Assert.Single(this.retrievedColumns);
            Assert.False(columns.AllColumns);
            Assert.Equal(
                new[] { "defraimp_commoditytypeid", "defraimp_countryoforiginid" },
                columns.Columns.OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void Invoke_CountryAndCommodity_QueriesTheRiskLevelOfThatCountryAndCommodityOnly()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            var query = Assert.Single(this.riskQueries);
            Assert.Equal(RiskTable, query.EntityName);
            Assert.Equal(new[] { RiskLevelAttribute }, query.ColumnSet.Columns);
            Assert.False(query.ColumnSet.AllColumns);
            Assert.True(query.UsesOnlyAndFilters());
            var conditions = query.GetAllConditions();
            Assert.Equal(2, conditions.Count);
            Assert.All(conditions, condition => Assert.Equal(ConditionOperator.Equal, condition.Operator));
            Assert.Equal(this.countryId, Assert.Single(conditions.Single(condition => condition.AttributeName == "defraimp_countryid").Values));
            Assert.Equal(this.commodityTypeId, Assert.Single(conditions.Single(condition => condition.AttributeName == "defraimp_commoditytypeid").Values));
            Assert.Empty(query.Orders);
        }

        [Fact]
        public void Invoke_RiskLevelRecordWithoutARiskLevel_ClearsTheRiskLevelAndSetsTheNoCorrespondingRiskLevelStatus()
        {
            this.Arrange(this.RiskRecord(null));

            this.Invoke(ImportApplicationInput, this.Reference());

            this.AssertCleared(defraimp_importapplication_defraimp_importrisklevelstatus.UnabletoAutomaticallyRiskAssessNoCorrespondingRiskLevel);
        }

        [Fact]
        public void Invoke_NoRiskLevelRecordForTheCountryAndCommodity_ClearsTheRiskLevelAndSetsTheNoCorrespondingRiskLevelStatus()
        {
            this.Arrange();

            this.Invoke(ImportApplicationInput, this.Reference());

            this.AssertCleared(defraimp_importapplication_defraimp_importrisklevelstatus.UnabletoAutomaticallyRiskAssessNoCorrespondingRiskLevel);
        }

        [Fact]
        public void Invoke_SeveralRiskLevelRecords_UsesTheFirstReturned()
        {
            // Suspected defect, preserved: the query is neither ordered nor limited, so with duplicate records the first
            // one the service returns is used. Delete this test when the choice is decided.
            var other = Guid.NewGuid();
            this.Arrange(this.RiskRecord(this.riskLevelId), this.RiskRecord(other));

            this.Invoke(ImportApplicationInput, this.Reference());

            var update = Assert.Single(this.updates);
            Assert.Equal(this.riskLevelId, update.GetAttributeValue<EntityReference>(RiskLevelAttribute).Id);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(false, false)]
        public void Invoke_CountryOrCommodityMissing_ClearsTheRiskLevelSetsTheMissingDataStatusAndDoesNotQuery(bool hasCountry, bool hasCommodity)
        {
            this.Arrange(hasCountry, hasCommodity, this.RiskRecord(this.riskLevelId));

            this.Invoke(ImportApplicationInput, this.Reference());

            this.AssertCleared(defraimp_importapplication_defraimp_importrisklevelstatus.UnabletoAutomaticallyRiskAssessMissingData);
            Assert.Equal(new[] { "Retrieve:" + ApplicationTable, "Update:" + ApplicationTable }, this.Events());
        }

        [Fact]
        public void Invoke_ApplicationRetrieveFails_TheFailureReachesTheCallerAndNothingIsQueriedOrWritten()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));
            var failure = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The retrieve failed.");
            this.Runtime.Service
                .Setup(service => service.Retrieve(ApplicationTable, this.applicationId, It.IsAny<ColumnSet>()))
                .Throws(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(ImportApplicationInput, this.Reference()));

            Assert.Contains(exception.Flatten(), inner => inner is FaultException<OrganizationServiceFault>);
            Assert.Equal(new[] { "Retrieve:" + ApplicationTable }, this.Events());
        }

        [Fact]
        public void Invoke_RiskLevelQueryFails_TheFailureReachesTheCallerAndNothingIsWritten()
        {
            this.Arrange();
            var failure = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The query failed.");
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(failure);
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<RetrieveMultipleRequest>()))
                .Throws(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(ImportApplicationInput, this.Reference()));

            Assert.Contains(exception.Flatten(), inner => inner is FaultException<OrganizationServiceFault>);
            Assert.DoesNotContain(this.Events(), name => name.StartsWith("Update:", StringComparison.Ordinal));
        }

        [Fact]
        public void Invoke_ApplicationUpdateFails_TheFailureReachesTheCaller()
        {
            this.Arrange(this.RiskRecord(this.riskLevelId));
            var failure = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The update failed.");
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Throws(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(ImportApplicationInput, this.Reference()));

            Assert.Contains(exception.Flatten(), inner => inner is FaultException<OrganizationServiceFault>);
        }

        private static string Describe(IInvocation invocation)
        {
            switch (invocation.Method.Name)
            {
                case nameof(IOrganizationService.Retrieve):
                    return "Retrieve:" + invocation.Arguments[0];
                case nameof(IOrganizationService.Update):
                    return "Update:" + ((Entity)invocation.Arguments[0]).LogicalName;
                case nameof(IOrganizationService.RetrieveMultiple):
                    return "Query:" + ((QueryExpression)invocation.Arguments[0]).EntityName;
                case nameof(IOrganizationService.Execute):
                    return "Query:" + ((QueryExpression)((RetrieveMultipleRequest)invocation.Arguments[0]).Query).EntityName;
                default:
                    return invocation.Method.Name;
            }
        }

        // The attributes the update carries, apart from the record's own identifier.
        private static IEnumerable<string> ChangedAttributes(Entity update)
        {
            return update.Attributes.Keys.Where(name => name != defraimp_importapplication.Fields.defraimp_importapplicationId);
        }

        private static defraimp_importapplication_defraimp_importrisklevelstatus StatusOf(Entity update)
        {
            return (defraimp_importapplication_defraimp_importrisklevelstatus)update.GetAttributeValue<OptionSetValue>(StatusAttribute).Value;
        }

        private void AssertCleared(defraimp_importapplication_defraimp_importrisklevelstatus status)
        {
            var update = Assert.Single(this.updates);
            Assert.Equal(this.applicationId, update.Id);
            Assert.True(update.Attributes.ContainsKey(RiskLevelAttribute), "The update must carry the risk level, so that it is cleared.");
            Assert.Null(update[RiskLevelAttribute]);
            Assert.Equal(status, StatusOf(update));
            Assert.Equal(
                new[] { RiskLevelAttribute, StatusAttribute },
                ChangedAttributes(update).OrderBy(name => name, StringComparer.Ordinal));
        }

        private EntityReference Reference()
        {
            return new EntityReference(ApplicationTable, this.applicationId);
        }

        private Entity RiskRecord(Guid? riskLevel)
        {
            var record = new defraimp_importcountrycommodityrisklevel { Id = Guid.NewGuid() };
            if (riskLevel.HasValue)
            {
                record.defraimp_importrisklevelid = new EntityReference(defraimp_importrisklevel.EntityLogicalName, riskLevel.Value);
            }

            return record;
        }

        // The calls made on the service, in order, as "Retrieve:", "Query:" or "Update:" and the table.
        private IList<string> Events()
        {
            return this.Runtime.Service.Invocations.Select(Describe).ToList();
        }

        private void Arrange(params Entity[] riskRecords)
        {
            this.Arrange(true, true, riskRecords);
        }

        private void Arrange(bool hasCountry, bool hasCommodity, params Entity[] riskRecords)
        {
            var application = new defraimp_importapplication { Id = this.applicationId };
            if (hasCountry)
            {
                application.defraimp_CountryofOriginId = new EntityReference("defra_country", this.countryId);
            }

            if (hasCommodity)
            {
                application.defraimp_CommodityTypeId = new EntityReference("defraexp_commoditytype", this.commodityTypeId);
            }

            this.Runtime.Service
                .Setup(service => service.Retrieve(ApplicationTable, this.applicationId, It.IsAny<ColumnSet>()))
                .Callback<string, Guid, ColumnSet>((name, id, columns) => this.retrievedColumns.Add(columns))
                .Returns(application);

            this.riskQueries = this.Runtime.Service.ReturnsRecords(RiskTable, riskRecords);
        }
    }
}
