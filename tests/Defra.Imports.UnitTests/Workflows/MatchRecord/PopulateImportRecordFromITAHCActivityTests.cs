namespace Defra.Imports.UnitTests.Workflows.MatchRecord
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.ServiceModel;
    using System.Xml;
    using Defra.Imports.UnitTests.FieldMapping;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.MatchRecord;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // Characterises the match mapping logic through its primary entry point, so that the same cases run before and
    // after the migration. A match record chooses, for each section of the mapping file, whether the ITAHC or the
    // importer notification is the source, and this activity copies from the ITAHC the sections whose flag is true.
    // PopulateImportRecordFromImporterNotificationActivityTests holds the short set for the other activity. After the
    // migration the cases that concern the logic move to the application service's tests.
    public sealed class PopulateImportRecordFromITAHCActivityTests : WorkflowActivityTestBase<PopulateImportRecordFromITAHC>
    {
        private const string MatchRecordInput = "MatchRecord";
        private const string SourceInput = "ITAHCToMapFrom";
        private const string TargetInput = "ImportRecordToMapTo";
        private const string ResourceInput = "FieldMappingResource";
        private const string OverwriteInput = "OverwriteExistingFields";

        private readonly EntityReference matchRecord = new EntityReference("defraimp_matchrecord", Guid.NewGuid());
        private readonly EntityReference source = new EntityReference("defraimp_itahc", Guid.NewGuid());
        private readonly EntityReference target = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference resource = new EntityReference("webresource", Guid.NewGuid());
        private readonly FieldMappingDataverse dataverse;

        public PopulateImportRecordFromITAHCActivityTests()
        {
            this.dataverse = new FieldMappingDataverse(this.Runtime.Service);
            this.dataverse.AddResource(this.resource, FieldMappingTestData.MatchMappings());
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(true));

            var sourceValues = new Dictionary<string, object>();
            foreach (var section in new[] { FieldMappingTestData.Generic }.Concat(FieldMappingTestData.Sections))
            {
                sourceValues[FieldMappingTestData.SourceField(section)] = section + " from source";
            }

            this.dataverse.AddRecord(this.source, sourceValues);
            this.dataverse.AddRecord(this.target, new Dictionary<string, object> { { FieldMappingTestData.TargetField(FieldMappingTestData.Generic), "Generic existing" } });
        }

        [Theory]
        [InlineData(MatchRecordInput, typeof(InArgument<EntityReference>), "The Match Record that is calling this workflow", "defraimp_matchrecord")]
        [InlineData(SourceInput, typeof(InArgument<EntityReference>), "ITAHC Record to copy from", "defraimp_itahc")]
        [InlineData(TargetInput, typeof(InArgument<EntityReference>), "Import Record to copy to", "defraimp_importapplication")]
        [InlineData(ResourceInput, typeof(InArgument<EntityReference>), "Field Mapping XML Web Resource", "webresource")]
        [InlineData(OverwriteInput, typeof(InArgument<bool>), "Overwrite existing fields?", null)]
        public void Activity_Input_IsARequiredArgumentWithItsRegisteredName(string name, Type type, string displayName, string referenceTarget)
        {
            var property = typeof(PopulateImportRecordFromITAHC).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>()?.EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheFiveInputsAndNoOutputs()
        {
            var arguments = typeof(PopulateImportRecordFromITAHC)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { MatchRecordInput, SourceInput, TargetInput, ResourceInput, OverwriteInput }.OrderBy(name => name, StringComparer.Ordinal),
                arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(PopulateImportRecordFromITAHC).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_ValidInputs_ReadsTheMatchRecordThenTheResourceOnceThenTheSourceThenTheTargetAndUpdatesTheTargetOnce()
        {
            this.Invoke(this.Inputs());

            Assert.Equal(
                new[]
                {
                    "Retrieve defraimp_matchrecord",
                    "Retrieve webresource",
                    "Retrieve defraimp_itahc",
                    "Retrieve defraimp_importapplication",
                    "Update defraimp_importapplication",
                },
                this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_AllFlagsTrue_MapsTheGenericSectionAndEverySection()
        {
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(true));

            this.Invoke(this.Inputs());

            var expected = new[] { FieldMappingTestData.Generic }.Concat(FieldMappingTestData.Sections).ToList();
            Assert.Equal(expected.Select(FieldMappingTestData.SourceField), this.SourceColumnsRead());
            Assert.Equal(expected.Select(FieldMappingTestData.TargetField), this.TargetColumnsRead());
        }

        [Fact]
        public void Invoke_ValidInputs_UsesTheServiceOfTheExecutingUser()
        {
            this.Invoke(this.Inputs());

            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_ValidInputs_ReturnsNoOutputs()
        {
            var output = this.Invoke(this.Inputs());

            Assert.Empty(output);
        }

        [Fact]
        public void Invoke_UpdateFails_TheFaultReachesTheCallerUnchanged()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The target could not be updated.");
            this.dataverse.UpdateFailure = fault;

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, fault));
        }

        [Theory]
        [InlineData(MatchRecordInput)]
        [InlineData(SourceInput)]
        [InlineData(TargetInput)]
        [InlineData(ResourceInput)]
        [InlineData(OverwriteInput)]
        public void Invoke_InputLeftOut_FailsAndCallsNothing(string omitted)
        {
            var inputs = this.Inputs();
            inputs.Remove(omitted);

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.dataverse.Calls);
        }

        [Theory]
        [InlineData(MatchRecordInput)]
        [InlineData(SourceInput)]
        [InlineData(TargetInput)]
        [InlineData(ResourceInput)]
        public void Invoke_ReferenceInputIsNull_FailsAndCallsNothing(string nulled)
        {
            var inputs = this.Inputs();
            inputs[nulled] = null;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.dataverse.Calls);
        }

        private IDictionary<string, bool> Flags(bool value)
        {
            return FieldMappingTestData.Flags.ToDictionary(flag => flag, flag => value);
        }

        private IList<string> SourceColumnsRead()
        {
            return Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_itahc").Columns;
        }

        private IList<string> TargetColumnsRead()
        {
            return Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_importapplication").Columns;
        }

        private IDictionary<string, object> Inputs(bool overwrite = true)
        {
            return new Dictionary<string, object>
            {
                { MatchRecordInput, this.matchRecord },
                { SourceInput, this.source },
                { TargetInput, this.target },
                { ResourceInput, this.resource },
                { OverwriteInput, overwrite },
            };
        }
    }
}
