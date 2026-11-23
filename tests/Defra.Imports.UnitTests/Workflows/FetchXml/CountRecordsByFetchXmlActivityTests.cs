namespace Defra.Imports.UnitTests.Workflows.FetchXml
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.Utils;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // The primary entry point of the FetchXML activities. The full set of cases for the template and the query was
    // written here, run against the legacy code, and then moved to FetchXmlTemplateFetcherTests and
    // FetchXmlRecordCounterTests. What remains proves that the activity is wired to that logic: its argument contract,
    // the primary record taken from the workflow context, one success case and the failures. It drives the real
    // activity through WorkflowInvoker against a strict simulated service.
    public sealed class CountRecordsByFetchXmlActivityTests : WorkflowActivityTestBase<CountRecordsByFetchXml>
    {
        private const string EntityInput = "EntitySchemaName";
        private const string ConditionsInput = "FetchXmlConditions";
        private const string LinkEntitiesInput = "FetchXmlLinkEntities";
        private const string CountOutput = "Count";
        private const string TableName = "defraimp_postimportcheck";
        private const string Conditions = "<condition attribute='statecode' operator='eq' value='0' />";

        private readonly Guid primaryId = Guid.NewGuid();
        private readonly FetchXmlDataverse dataverse;

        public CountRecordsByFetchXmlActivityTests()
        {
            this.dataverse = new FetchXmlDataverse(this.Runtime.Service);
            this.Runtime.Context.SetupGet(context => context.PrimaryEntityName).Returns("defraimp_importapplication");
            this.Runtime.Context.SetupGet(context => context.PrimaryEntityId).Returns(this.primaryId);
        }

        [Theory]
        [InlineData(EntityInput, typeof(InArgument<string>), "Lookup Entity (Schema) Name", true)]
        [InlineData(ConditionsInput, typeof(InArgument<string>), "Fetch XML Conditions", true)]
        [InlineData(LinkEntitiesInput, typeof(InArgument<string>), "Fetch XML Link Entities", false)]
        public void Activity_Input_HasItsRegisteredNameTypeAndRequirement(string name, Type type, string displayName, bool required)
        {
            var property = typeof(CountRecordsByFetchXml).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.Equal(required, property.GetCustomAttribute<RequiredArgumentAttribute>() != null);
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Null(property.GetCustomAttribute<ReferenceTargetAttribute>());
        }

        [Fact]
        public void Activity_Output_IsTheCount()
        {
            var property = typeof(CountRecordsByFetchXml).GetProperty(CountOutput);

            Assert.Equal(typeof(OutArgument<int>), property.PropertyType);
            Assert.Equal("Count", property.GetCustomAttribute<OutputAttribute>().Name);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheThreeInputsAndTheOutput()
        {
            var arguments = typeof(CountRecordsByFetchXml)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { CountOutput, EntityInput, ConditionsInput, LinkEntitiesInput },
                arguments.OrderBy(name => name, StringComparer.Ordinal));
        }

        [Fact]
        public void Invoke_ValidInputs_SendsOneAggregateFetchAndReturnsItsCount()
        {
            this.dataverse.WithResults(CountResult(3));

            var output = this.Invoke(this.Inputs());

            var fetch = Assert.Single(this.dataverse.FetchXml);
            Assert.Equal(
                "<fetch aggregate='true'><entity name='" + TableName + "' >"
                + "<attribute name='statecode' alias='count' aggregate='count' />"
                + "<filter>" + Conditions + "</filter></entity></fetch>",
                fetch);
            Assert.Equal(3, output[CountOutput]);
        }

        [Fact]
        public void Invoke_ValidInputs_UsesTheServiceOfTheExecutingUser()
        {
            this.dataverse.WithResults(CountResult(1));

            this.Invoke(this.Inputs());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_FieldPlaceholder_ReadsThePrimaryRecordColumnsAndSubstitutesTheValueBeforeTheFetch()
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_name"] = "IMP-001" })
                .WithResults(CountResult(1));

            this.Invoke(this.Inputs(conditions: "<condition attribute='defraimp_ref' operator='eq' value='{{defraimp_name}}' />"));

            var retrieve = Assert.Single(this.dataverse.Retrieves);
            Assert.Equal("defraimp_importapplication", retrieve.EntityName);
            Assert.Equal(this.primaryId, retrieve.Id);
            Assert.Equal(new[] { "defraimp_name" }, retrieve.Columns);
            Assert.Equal(new[] { "Retrieve", "RetrieveMultiple" }, this.dataverse.Calls);
            Assert.Contains("<filter><condition attribute='defraimp_ref' operator='eq' value='IMP-001' /></filter>", Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Invoke_FetchFails_TheFailureReachesTheCallerUnchanged()
        {
            var failure = new SimulatedFailureException("The fetch failed.");
            this.dataverse.WithFailingFetch(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, failure));
        }

        [Theory]
        [InlineData(EntityInput)]
        [InlineData(ConditionsInput)]
        public void Invoke_RequiredInputLeftOut_FailsAndCallsNothing(string omitted)
        {
            var inputs = this.Inputs();
            inputs.Remove(omitted);

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
        }

        [Theory]
        [InlineData(EntityInput, null)]
        [InlineData(EntityInput, "")]
        [InlineData(ConditionsInput, null)]
        [InlineData(ConditionsInput, "")]
        public void Invoke_RequiredInputNullOrEmpty_FailsAndCallsNothing(string name, string value)
        {
            var inputs = this.Inputs();
            inputs[name] = value;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
        }

        [Fact]
        public void Invoke_LinkEntitiesLeftOut_IsAcceptedAndAddsNothing()
        {
            this.dataverse.WithResults(CountResult(1));
            var inputs = this.Inputs();
            inputs.Remove(LinkEntitiesInput);

            this.Invoke(inputs);

            Assert.EndsWith("</filter></entity></fetch>", Assert.Single(this.dataverse.FetchXml));
        }

        private static Entity CountResult(object count)
        {
            return new Entity(TableName) { ["count"] = new AliasedValue(TableName, "statecode", count) };
        }

        private IDictionary<string, object> Inputs(string conditions = Conditions, string links = null)
        {
            return new Dictionary<string, object>
            {
                { EntityInput, TableName },
                { ConditionsInput, conditions },
                { LinkEntitiesInput, links },
            };
        }
    }
}
