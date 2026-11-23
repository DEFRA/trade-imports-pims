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
    using Defra.Imports.Xrm.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Messages;
    using Microsoft.Xrm.Sdk.Query;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // Characterises the activity through WorkflowInvoker, so that the same cases run before and after its migration.
    // Despite its name nothing is random: when the autonumber count of import applications has reached the inspection
    // coverage count, the application is flagged as P1 and the count is reset. The activity catches every failure.
    public sealed class RandomRiskAssessmentTests : WorkflowActivityTestBase<RandomRiskAssessment>
    {
        private const string ImportApplicationInput = "ImportApplication";
        private const string AutonumberKey = "defraimp_ImportApplicationRecordCount";
        private const string CoverageKey = "defraimp_inspectionCoverageCount";
        private const string Faulted = "Unhandled exception raised";

        private static readonly string ApplicationTable = defraimp_importapplication.EntityLogicalName;
        private static readonly string RiskLevelTable = defraimp_importrisklevel.EntityLogicalName;
        private static readonly string AutonumberTable = defraimp_autonumber.EntityLogicalName;
        private static readonly string ConfigurationTable = defraexp_configurationparameter.EntityLogicalName;

        private readonly Guid applicationId = Guid.NewGuid();
        private readonly Guid p1Id = Guid.NewGuid();
        private readonly Guid autonumberId = Guid.NewGuid();
        private readonly Guid currentRiskLevelId = Guid.NewGuid();
        private readonly IList<Entity> updates = new List<Entity>();
        private readonly IList<ColumnSet> retrievedColumns = new List<ColumnSet>();
        private IList<QueryExpression> riskLevelQueries;
        private IList<QueryExpression> autonumberQueries;
        private IList<QueryExpression> configurationQueries;

        public RandomRiskAssessmentTests()
        {
            this.Runtime.Service
                .Setup(service => service.Update(It.IsAny<Entity>()))
                .Callback<Entity>(entity => this.updates.Add(entity));
        }

        [Fact]
        public void Activity_ImportApplicationInput_IsAnOptionalImportApplicationReference()
        {
            var property = typeof(RandomRiskAssessment).GetProperty(ImportApplicationInput);

            Assert.Equal(typeof(InArgument<EntityReference>), property.PropertyType);
            Assert.Equal("Import Application", property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(defraimp_importapplication.EntityLogicalName, property.GetCustomAttribute<ReferenceTargetAttribute>().EntityName);
            Assert.Null(property.GetCustomAttribute<RequiredArgumentAttribute>());
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheImportApplicationArgumentAndNoOutputs()
        {
            var arguments = typeof(RandomRiskAssessment)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .ToList();

            Assert.Equal(new[] { ImportApplicationInput }, arguments.Select(property => property.Name));
            Assert.DoesNotContain(arguments, property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Activity_Registration_KeepsTheClassNameAndNamespace()
        {
            Assert.Equal("Defra.Imports.Xrm.Workflows.RandomRiskAssessment", typeof(RandomRiskAssessment).FullName);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Invoke_ImportApplicationOmittedOrNull_IsTracedAndSwallowedAndNothingIsRead(bool passNull)
        {
            this.Arrange(currentNumber: 10, coverage: "10");
            var inputs = passNull
                ? new Dictionary<string, object> { { ImportApplicationInput, null } }
                : new Dictionary<string, object>();

            var outputs = this.Invoke(inputs);

            Assert.Empty(outputs);
            Assert.Empty(this.Events());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Theory]
        [InlineData(10, "10")]
        [InlineData(11, "10")]
        [InlineData(0, "0")]
        public void Invoke_CountReachesCoverage_FlagsTheApplicationAsP1AndResetsTheCounterInOrder(int number, string coverage)
        {
            this.Arrange(number, coverage);

            var outputs = this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Empty(outputs);
            Assert.Equal(
                new[]
                {
                    "Retrieve:" + ApplicationTable,
                    "Query:" + RiskLevelTable,
                    "Query:" + AutonumberTable,
                    "Query:" + ConfigurationTable,
                    "Update:" + ApplicationTable,
                    "Query:" + AutonumberTable,
                    "Update:" + AutonumberTable,
                },
                this.Events());
            Assert.DoesNotContain(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_CountReachesCoverage_UpdatesTheApplicationWithTheP1RiskLevelAndRandomInspectionStatus()
        {
            this.Arrange(10, "10");

            this.Invoke(ImportApplicationInput, this.Reference());

            var update = this.updates.First(entity => entity.LogicalName == ApplicationTable);
            Assert.Equal(this.applicationId, update.Id);
            var risk = update.GetAttributeValue<EntityReference>(defraimp_importapplication.Fields.defraimp_importrisklevelid);
            Assert.Equal(RiskLevelTable, risk.LogicalName);
            Assert.Equal(this.p1Id, risk.Id);
            Assert.Equal(
                (int)defraimp_importapplication_defraimp_importrisklevelstatus.RandomInspection,
                update.GetAttributeValue<OptionSetValue>(defraimp_importapplication.Fields.defraimp_ImportRiskLevelStatus).Value);
        }

        [Fact]
        public void Invoke_CountReachesCoverage_SetsTheAutonumberRecordToZero()
        {
            this.Arrange(10, "10");

            this.Invoke(ImportApplicationInput, this.Reference());

            var update = this.updates.Single(entity => entity.LogicalName == AutonumberTable);
            Assert.Equal(this.autonumberId, update.Id);
            Assert.Equal(0, update.GetAttributeValue<int?>(defraimp_autonumber.Fields.defraimp_CurrentNumber));
            Assert.Equal(2, this.updates.Count);
        }

        [Theory]
        [InlineData(9, "10")]
        [InlineData(0, "1")]
        public void Invoke_CountBelowCoverage_ReadsEachRecordOnceAndWritesNothing(int number, string coverage)
        {
            this.Arrange(number, coverage);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(
                new[]
                {
                    "Retrieve:" + ApplicationTable,
                    "Query:" + RiskLevelTable,
                    "Query:" + AutonumberTable,
                    "Query:" + ConfigurationTable,
                },
                this.Events());
            Assert.Empty(this.updates);
            Assert.DoesNotContain(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_Reads_AskForTheApplicationsRiskLevelTheP1LevelTheCounterAndTheCoverageSetting()
        {
            this.Arrange(9, "10");

            this.Invoke(ImportApplicationInput, this.Reference());

            // The application is retrieved by identifier for its risk level only.
            Assert.Equal(new[] { defraimp_importapplication.Fields.defraimp_importrisklevelid }, Assert.Single(this.retrievedColumns).Columns);

            var riskLevelQuery = Assert.Single(this.riskLevelQueries);
            var name = Assert.Single(riskLevelQuery.GetAllConditions());
            Assert.Equal(defraimp_importrisklevel.Fields.defraimp_name, name.AttributeName);
            Assert.Equal(ConditionOperator.Equal, name.Operator);
            Assert.Equal("P1", Assert.Single(name.Values));

            var autonumberQuery = Assert.Single(this.autonumberQueries);
            var key = Assert.Single(autonumberQuery.GetAllConditions());
            Assert.Equal(defraimp_autonumber.Fields.defraimp_Key, key.AttributeName);
            Assert.Equal(ConditionOperator.Equal, key.Operator);
            Assert.Equal(AutonumberKey, Assert.Single(key.Values));
            Assert.False(autonumberQuery.ColumnSet.AllColumns);
            Assert.Contains(defraimp_autonumber.Fields.defraimp_CurrentNumber, autonumberQuery.ColumnSet.Columns);

            var configurationQuery = Assert.Single(this.configurationQueries);
            var setting = Assert.Single(configurationQuery.GetAllConditions());
            Assert.Equal(defraexp_configurationparameter.Fields.defraexp_Key, setting.AttributeName);
            Assert.Equal(ConditionOperator.Equal, setting.Operator);
            Assert.Equal(CoverageKey, Assert.Single(setting.Values));
        }

        [Theory]
        [InlineData("0", true)]
        [InlineData("1", false)]
        public void Invoke_AutonumberWithNoCurrentNumber_CountsAsZero(string coverage, bool flagged)
        {
            this.Arrange(null, coverage);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(flagged, this.updates.Any(entity => entity.LogicalName == ApplicationTable));
            Assert.DoesNotContain(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_AnyOutcome_UsesTheServiceOfTheExecutingUser()
        {
            this.Arrange(10, "10");

            this.Invoke(ImportApplicationInput, this.Reference());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.AtLeastOnce());
            this.Runtime.Factory.VerifyNoOtherCalls();
        }

        // Suspected defect: the application's risk level is compared with the P1 reference by object, so it never
        // matches, and an application that is already P1 is processed like any other. Delete when it is fixed.
        [Fact]
        public void Invoke_ApplicationAlreadyP1_IsProcessedAsIfItWereNot()
        {
            this.Arrange(10, "10", currentRiskLevelId: this.p1Id);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(2, this.updates.Count);
            Assert.Equal(
                this.p1Id,
                this.updates.First(entity => entity.LogicalName == ApplicationTable)
                    .GetAttributeValue<EntityReference>(defraimp_importapplication.Fields.defraimp_importrisklevelid).Id);
        }

        [Fact]
        public void Invoke_ApplicationRetrieveFails_IsTracedAndSwallowedAndNothingElseIsDone()
        {
            this.Arrange(10, "10");
            this.Runtime.Service
                .Setup(service => service.Retrieve(ApplicationTable, this.applicationId, It.IsAny<ColumnSet>()))
                .Throws(new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The service failed."));

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(new[] { "Retrieve:" + ApplicationTable }, this.Events());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_P1RiskLevelMissing_IsTracedAndSwallowedAndNothingIsWritten()
        {
            this.Arrange(10, "10", p1Exists: false);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(new[] { "Retrieve:" + ApplicationTable, "Query:" + RiskLevelTable }, this.Events());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_AutonumberMissing_IsTracedAndSwallowedAndNothingIsWritten()
        {
            this.Arrange(10, "10", autonumberExists: false);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(
                new[] { "Retrieve:" + ApplicationTable, "Query:" + RiskLevelTable, "Query:" + AutonumberTable },
                this.Events());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("ten")]
        [InlineData("1.5")]
        public void Invoke_CoverageSettingMissingEmptyOrNotAWholeNumber_IsTracedAndSwallowedAndNothingIsWritten(string coverage)
        {
            this.Arrange(10, coverage);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Empty(this.updates);
            Assert.Equal("Query:" + ConfigurationTable, this.Events().Last());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_CoverageSettingRecordMissing_IsTracedAndSwallowedAndNothingIsWritten()
        {
            this.Arrange(10, "10", coverageExists: false);

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Empty(this.updates);
            Assert.Equal("Query:" + ConfigurationTable, this.Events().Last());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        [Fact]
        public void Invoke_ApplicationUpdateFails_IsTracedAndSwallowedAndTheCounterIsNotReset()
        {
            this.Arrange(10, "10");
            this.Runtime.Service
                .Setup(service => service.Update(It.Is<Entity>(entity => entity.LogicalName == ApplicationTable)))
                .Throws(new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The update failed."));

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(
                new[]
                {
                    "Retrieve:" + ApplicationTable,
                    "Query:" + RiskLevelTable,
                    "Query:" + AutonumberTable,
                    "Query:" + ConfigurationTable,
                    "Update:" + ApplicationTable,
                },
                this.Events());
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        // Suspected defect: the two writes are not atomic, so a failure of the second leaves the application flagged as
        // P1 and the counter unreset, and the failure is swallowed. Delete when it is fixed.
        [Fact]
        public void Invoke_CounterUpdateFails_IsTracedAndSwallowedAfterTheApplicationWasAlreadyUpdated()
        {
            this.Arrange(10, "10");
            this.Runtime.Service
                .Setup(service => service.Update(It.Is<Entity>(entity => entity.LogicalName == AutonumberTable)))
                .Throws(new InvalidPluginExecutionException("The counter could not be updated."));

            this.Invoke(ImportApplicationInput, this.Reference());

            Assert.Equal(
                new[] { "Update:" + ApplicationTable, "Update:" + AutonumberTable },
                this.Events().Where(entry => entry.StartsWith("Update:", StringComparison.Ordinal)));
            Assert.Contains(this.Runtime.Tracing.Messages, message => message.Contains(Faulted));
        }

        private EntityReference Reference()
        {
            return new EntityReference(ApplicationTable, this.applicationId);
        }

        // The calls made on the service, in order, as "Retrieve:", "Query:" or "Update:" and the table.
        private IList<string> Events()
        {
            return this.Runtime.Service.Invocations.Select(Describe).ToList();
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

        private void Arrange(
            int? currentNumber,
            string coverage,
            Guid? currentRiskLevelId = null,
            bool p1Exists = true,
            bool autonumberExists = true,
            bool coverageExists = true)
        {
            var application = new defraimp_importapplication
            {
                Id = this.applicationId,
                defraimp_importrisklevelid = new EntityReference(RiskLevelTable, currentRiskLevelId ?? this.currentRiskLevelId),
            };
            this.Runtime.Service
                .Setup(service => service.Retrieve(ApplicationTable, this.applicationId, It.IsAny<ColumnSet>()))
                .Callback<string, Guid, ColumnSet>((name, id, columns) => this.retrievedColumns.Add(columns))
                .Returns(application);

            var p1 = p1Exists ? new Entity[] { new defraimp_importrisklevel { Id = this.p1Id, defraimp_name = "P1" } } : new Entity[0];
            this.riskLevelQueries = this.Runtime.Service.ReturnsRecords(RiskLevelTable, p1);

            var autonumber = autonumberExists
                ? new Entity[] { new defraimp_autonumber { Id = this.autonumberId, defraimp_Key = AutonumberKey, defraimp_CurrentNumber = currentNumber } }
                : new Entity[0];
            this.autonumberQueries = this.Runtime.Service.ReturnsRecords(AutonumberTable, autonumber);

            var setting = coverageExists
                ? new Entity[] { new defraexp_configurationparameter { Id = Guid.NewGuid(), defraexp_Key = CoverageKey, defraexp_Value = coverage } }
                : new Entity[0];
            this.configurationQueries = this.Runtime.Service.ReturnsRecords(ConfigurationTable, setting);
        }
    }
}
