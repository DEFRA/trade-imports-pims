namespace Defra.Imports.UnitTests.Workflows.MatchRecord
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.UnitTests.Workflows.FieldMapping;
    using Defra.Imports.Workflows.MatchRecord;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // The short set for the second activity that shares the match mapping logic. It differs from the primary entry
    // point (PopulateImportRecordFromITAHCActivityTests, which holds the full set) in the name, display name and
    // reference target of the source argument, the table that it reads, and the flag value that chooses a section: it
    // copies from the importer notification the sections whose flag is false.
    public sealed class PopulateImportRecordFromImporterNotificationActivityTests : WorkflowActivityTestBase<PopulateImportRecordFromImporterNotification>
    {
        private const string MatchRecordInput = "MatchRecord";
        private const string SourceInput = "ImporterNotificationToMapFrom";
        private const string TargetInput = "ImportRecordToMapTo";
        private const string ResourceInput = "FieldMappingResource";
        private const string OverwriteInput = "OverwriteExistingFields";

        private readonly EntityReference matchRecord = new EntityReference("defraimp_matchrecord", Guid.NewGuid());
        private readonly EntityReference source = new EntityReference("defraimp_importernotification", Guid.NewGuid());
        private readonly EntityReference target = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference resource = new EntityReference("webresource", Guid.NewGuid());
        private readonly FieldMappingDataverse dataverse;

        public PopulateImportRecordFromImporterNotificationActivityTests()
        {
            this.dataverse = new FieldMappingDataverse(this.Runtime.Service);
            this.dataverse.AddResource(this.resource, FieldMappingTestData.MatchMappings());
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(false));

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
        [InlineData(SourceInput, typeof(InArgument<EntityReference>), "Importer Notification Record to copy from", "defraimp_importernotification")]
        [InlineData(TargetInput, typeof(InArgument<EntityReference>), "Import Record to copy to", "defraimp_importapplication")]
        [InlineData(ResourceInput, typeof(InArgument<EntityReference>), "Field Mapping XML Web Resource", "webresource")]
        [InlineData(OverwriteInput, typeof(InArgument<bool>), "Overwrite existing fields?", null)]
        public void Activity_Input_IsARequiredArgumentWithItsRegisteredName(string name, Type type, string displayName, string referenceTarget)
        {
            var property = typeof(PopulateImportRecordFromImporterNotification).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>()?.EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheFiveInputsAndNoOutputs()
        {
            var arguments = typeof(PopulateImportRecordFromImporterNotification)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { MatchRecordInput, SourceInput, TargetInput, ResourceInput, OverwriteInput }.OrderBy(name => name, StringComparer.Ordinal),
                arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(PopulateImportRecordFromImporterNotification).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_ValidInputs_ReadsTheMatchRecordThenTheResourceOnceThenTheNotificationThenTheImportRecordAndUpdatesTheImportRecord()
        {
            var output = this.Invoke(this.Inputs());

            Assert.Equal(
                new[]
                {
                    "Retrieve defraimp_matchrecord",
                    "Retrieve webresource",
                    "Retrieve defraimp_importernotification",
                    "Retrieve defraimp_importapplication",
                    "Update defraimp_importapplication",
                },
                this.dataverse.Calls);
            Assert.Empty(output);
            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Times.Once());
        }

        [Fact]
        public void Invoke_AllFlagsFalse_MapsTheGenericSectionAndEverySection()
        {
            this.Invoke(this.Inputs());

            var expected = new[] { FieldMappingTestData.Generic }.Concat(FieldMappingTestData.Sections).ToList();
            Assert.Equal(expected.Select(FieldMappingTestData.SourceField), this.SourceColumnsRead());
            Assert.Equal(expected.Select(FieldMappingTestData.TargetField), this.TargetColumnsRead());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public void Invoke_OnlyOneFlagFalse_MapsTheGenericSectionAndThatSectionOnly(int index)
        {
            var flags = this.Flags(true);
            flags[FieldMappingTestData.Flags[index]] = false;
            this.dataverse.AddMatchRecord(this.matchRecord, flags);

            this.Invoke(this.Inputs());

            var section = FieldMappingTestData.Sections[index];
            Assert.Equal(
                new[] { FieldMappingTestData.SourceField(FieldMappingTestData.Generic), FieldMappingTestData.SourceField(section) },
                this.SourceColumnsRead());
            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("Generic from source", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Generic)]);
            Assert.Equal(section + " from source", updated[FieldMappingTestData.TargetField(section)]);
        }

        [Fact]
        public void Invoke_AllFlagsTrue_MapsTheGenericSectionOnly()
        {
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(true));

            this.Invoke(this.Inputs());

            Assert.Equal(new[] { FieldMappingTestData.SourceField(FieldMappingTestData.Generic) }, this.SourceColumnsRead());
        }

        [Fact]
        public void Invoke_FlagsNotSet_MapsTheGenericSectionOnly()
        {
            this.dataverse.AddMatchRecord(this.matchRecord, new Dictionary<string, bool>());

            this.Invoke(this.Inputs());

            Assert.Equal(new[] { FieldMappingTestData.SourceField(FieldMappingTestData.Generic) }, this.SourceColumnsRead());
        }

        [Fact]
        public void Invoke_OverwriteFalse_KeepsAnExistingTargetValueAndAddsAMissingOne()
        {
            this.Invoke(this.Inputs(overwrite: false));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("Generic existing", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Generic)]);
            Assert.Equal("Consignor from source", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Consignor)]);
        }

        [Fact]
        public void Invoke_MatchRecordInputIsNull_FailsAndCallsNothing()
        {
            var inputs = this.Inputs();
            inputs[MatchRecordInput] = null;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.dataverse.Calls);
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

        // Suspected defect, preserved: the check of the match record argument names the importer notification
        // argument, so the failure blames the wrong argument. Delete this test when that is decided.
        [Fact]
        public void Invoke_MatchRecordInputIsNull_FailsNamingTheImporterNotificationArgument()
        {
            var inputs = this.Inputs();
            inputs[MatchRecordInput] = null;

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(inputs));

            var missing = Assert.IsType<ArgumentNullException>(exception.Flatten().First(inner => inner is ArgumentNullException));
            Assert.Equal(SourceInput, missing.ParamName);
        }

        private IDictionary<string, bool> Flags(bool value)
        {
            return FieldMappingTestData.Flags.ToDictionary(flag => flag, flag => value);
        }

        private IList<string> SourceColumnsRead()
        {
            return Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_importernotification").Columns;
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
