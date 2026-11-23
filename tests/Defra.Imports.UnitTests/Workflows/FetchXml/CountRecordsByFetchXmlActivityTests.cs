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

    // The primary entry point of the FetchXML activities, so the full set of cases for the template and the query is
    // written here. It drives the real activity through WorkflowInvoker against a strict simulated service.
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

        public static IEnumerable<object[]> PlaceholderValues()
        {
            var id = new Guid("11111111-2222-3333-4444-555555555555");
            yield return new object[] { "a string value", "a string value" };
            yield return new object[] { 42, "42" };
            yield return new object[] { new EntityReference("account", id), "{11111111-2222-3333-4444-555555555555}" };
            yield return new object[] { id, "{11111111-2222-3333-4444-555555555555}" };
            yield return new object[] { new OptionSetValue(7), "7" };
            yield return new object[] { new Money(12.5m), "12.5" };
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
        public void Invoke_ValidInputs_ReadsOnlyAndWritesNothing()
        {
            this.dataverse.WithResults(CountResult(1));

            this.Invoke(this.Inputs());

            // The strict service rejects any other call, and the sole call is the fetch.
            Assert.Equal(new[] { "RetrieveMultiple" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_ZeroCount_ReturnsZero()
        {
            this.dataverse.WithResults(CountResult(0));

            var output = this.Invoke(this.Inputs());

            Assert.Equal(0, output[CountOutput]);
        }

        [Fact]
        public void Invoke_CountOfAnotherIntegralType_IsConvertedToAnInteger()
        {
            this.dataverse.WithResults(CountResult(5L));

            var output = this.Invoke(this.Inputs());

            Assert.Equal(5, output[CountOutput]);
        }

        [Fact]
        public void Invoke_SeveralRows_UsesTheFirst()
        {
            this.dataverse.WithResults(CountResult(4), CountResult(9));

            var output = this.Invoke(this.Inputs());

            Assert.Equal(4, output[CountOutput]);
        }

        [Fact]
        public void Invoke_LinkEntities_AreAddedAfterTheFilter()
        {
            this.dataverse.WithResults(CountResult(2));
            const string links = "<link-entity name='account' from='accountid' to='defraimp_accountid' />";

            this.Invoke(this.Inputs(links: links));

            Assert.Equal(
                "<fetch aggregate='true'><entity name='" + TableName + "' >"
                + "<attribute name='statecode' alias='count' aggregate='count' />"
                + "<filter>" + Conditions + "</filter>" + links + "</entity></fetch>",
                Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Invoke_NoPlaceholders_DoesNotReadThePrimaryRecord()
        {
            this.dataverse.WithResults(CountResult(1));

            this.Invoke(this.Inputs(conditions: "<condition attribute='x' operator='eq' value='{" + Guid.Empty + "}' />"));

            Assert.Empty(this.dataverse.Retrieves);
            Assert.Contains("value='{" + Guid.Empty + "}'", Assert.Single(this.dataverse.FetchXml));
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

        [Theory]
        [MemberData(nameof(PlaceholderValues))]
        public void Invoke_FieldPlaceholder_IsReplacedByTheValueInTheFormatTheFetchNeeds(object value, string expected)
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_value"] = value })
                .WithResults(CountResult(1));

            this.Invoke(this.Inputs(conditions: "<condition attribute='a' operator='eq' value='{{defraimp_value}}' />"));

            Assert.Contains("value='" + expected + "'", Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Invoke_SeveralPlaceholders_AreAllReplacedInPlaceAndTheColumnsAreAllRead()
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_first"] = "one", ["defraimp_second"] = "twenty-two" })
                .WithResults(CountResult(1));

            this.Invoke(this.Inputs(conditions: "<a v='{{defraimp_first}}' /><b v='{{defraimp_second}}' /><c v='{{defraimp_first}}' />"));

            Assert.Contains("<filter><a v='one' /><b v='twenty-two' /><c v='one' /></filter>", Assert.Single(this.dataverse.FetchXml));
            var columns = Assert.Single(this.dataverse.Retrieves).Columns;
            Assert.Contains("defraimp_first", columns);
            Assert.Contains("defraimp_second", columns);
        }

        [Fact]
        public void Invoke_PlaceholderInTheLinkEntities_IsReplacedToo()
        {
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_name"] = "IMP-001" })
                .WithResults(CountResult(1));

            this.Invoke(this.Inputs(links: "<link-entity name='a'><filter><condition attribute='n' operator='eq' value='{{defraimp_name}}' /></filter></link-entity>"));

            Assert.Contains("value='IMP-001'", Assert.Single(this.dataverse.FetchXml));
        }

        [Fact]
        public void Invoke_FieldPlaceholderForAnAttributeTheRecordLacks_FailsBeforeTheFetch()
        {
            // Suspected defect, preserved: an attribute with no value is not returned, so the lookup fails with a
            // KeyNotFoundException instead of substituting an empty value. Delete this test when it is decided.
            this.dataverse.WithPrimaryRecord(new Entity("defraimp_importapplication")).WithResults(CountResult(1));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs(conditions: "<c v='{{defraimp_name}}' />")));

            Assert.Contains(exception.Flatten(), inner => inner is KeyNotFoundException);
            Assert.Empty(this.dataverse.FetchXml);
        }

        [Fact]
        public void Invoke_PlaceholderWithACapital_IsRequestedInLowerCaseButLookedUpAsWritten()
        {
            // Suspected defect, preserved: the column is requested in lower case but the value is looked up with the
            // placeholder's own case. Delete this test when it is decided.
            this.dataverse
                .WithPrimaryRecord(new Entity("defraimp_importapplication") { ["defraimp_name"] = "IMP-001" })
                .WithResults(CountResult(1));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs(conditions: "<c v='{{Defraimp_Name}}' />")));

            Assert.Contains(exception.Flatten(), inner => inner is KeyNotFoundException);
            Assert.Equal(new[] { "defraimp_name" }, Assert.Single(this.dataverse.Retrieves).Columns);
            Assert.Empty(this.dataverse.FetchXml);
        }

        [Fact]
        public void Invoke_AdditionalPlaceholder_FailsBecauseNothingSuppliesItsValue()
        {
            // Suspected defect, preserved: a placeholder of the form {{name.value}} is recognised as an additional
            // value, which this activity never supplies, so the template cannot be completed. Delete this test when it
            // is decided.
            this.dataverse.WithResults(CountResult(1));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs(conditions: "<c v='{{extra.value}}' />")));

            Assert.Contains(exception.Flatten(), inner => inner is KeyNotFoundException);
            Assert.Empty(this.dataverse.Retrieves);
            Assert.Empty(this.dataverse.FetchXml);
        }

        [Fact]
        public void Invoke_NoRows_FailsAfterTheFetch()
        {
            // Suspected defect, preserved: an aggregate fetch normally returns a row, but when none comes back the
            // activity fails instead of counting zero. Delete this test when it is decided.
            this.dataverse.WithResults();

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => inner is InvalidOperationException);
            Assert.Single(this.dataverse.FetchXml);
        }

        [Fact]
        public void Invoke_FetchFails_TheFailureReachesTheCallerUnchanged()
        {
            var failure = new SimulatedFailureException("The fetch failed.");
            this.dataverse.WithFailingFetch(failure);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, failure));
        }

        [Fact]
        public void Invoke_ReadOfThePrimaryRecordFails_TheFailureReachesTheCallerAndNothingIsFetched()
        {
            var failure = new SimulatedFailureException("The retrieve failed.");
            this.dataverse.WithFailingPrimaryRecord(failure).WithResults(CountResult(1));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs(conditions: "<c v='{{defraimp_name}}' />")));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, failure));
            Assert.Empty(this.dataverse.FetchXml);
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
