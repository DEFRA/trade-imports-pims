namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.UnitTests.Workflows.FieldMapping;
    using Defra.Imports.Workflows.ImportApplication;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Xunit;

    // The short set for the second activity that shares the field mapping logic. It differs from the primary entry
    // point (MapFieldsFromItahcToImportRecordActivityTests, which holds the full set) in the name, display name and
    // reference target of the source argument and in the table that it reads.
    public sealed class MapFieldsFromNotificationToImportRecordActivityTests : WorkflowActivityTestBase<MapFieldsFromNotificationToImportRecord>
    {
        private const string SourceInput = "NotificationToMapFrom";
        private const string TargetInput = "ImportRecordToMapTo";
        private const string ResourceInput = "FieldMappingResource";
        private const string OverwriteInput = "OverwriteExistingFields";

        private readonly EntityReference source = new EntityReference("defraimp_importernotification", Guid.NewGuid());
        private readonly EntityReference target = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference resource = new EntityReference("webresource", Guid.NewGuid());
        private readonly FieldMappingDataverse dataverse;

        public MapFieldsFromNotificationToImportRecordActivityTests()
        {
            this.dataverse = new FieldMappingDataverse(this.Runtime.Service);
            this.dataverse.AddResource(this.resource, FieldMappingTestData.Mappings("src_a", "dst_a", "src_b", "dst_b"));
            this.dataverse.AddRecord(this.source, new Dictionary<string, object> { { "src_a", "A from source" }, { "src_b", "B from source" } });
            this.dataverse.AddRecord(this.target, new Dictionary<string, object> { { "dst_a", "A existing" } });
        }

        [Theory]
        [InlineData(SourceInput, typeof(InArgument<EntityReference>), "Importer Notification Record to map fields from", "defraimp_importernotification")]
        [InlineData(TargetInput, typeof(InArgument<EntityReference>), "Import Record to map fields to", "defraimp_importapplication")]
        [InlineData(ResourceInput, typeof(InArgument<EntityReference>), "Field Mapping XML Web Resource", "webresource")]
        [InlineData(OverwriteInput, typeof(InArgument<bool>), "Overwrite existing fields?", null)]
        public void Activity_Input_IsARequiredArgumentWithItsRegisteredName(string name, Type type, string displayName, string referenceTarget)
        {
            var property = typeof(MapFieldsFromNotificationToImportRecord).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>()?.EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheFourInputsAndNoOutputs()
        {
            var arguments = typeof(MapFieldsFromNotificationToImportRecord)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { SourceInput, TargetInput, ResourceInput, OverwriteInput }.OrderBy(name => name, StringComparer.Ordinal),
                arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(MapFieldsFromNotificationToImportRecord).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_OverwriteTrue_ReadsTheResourceTwiceThenTheNotificationThenTheImportRecordAndReplacesTheValues()
        {
            this.Invoke(this.Inputs(overwrite: true));

            Assert.Equal(
                new[]
                {
                    "Retrieve webresource",
                    "Retrieve webresource",
                    "Retrieve defraimp_importernotification",
                    "Retrieve defraimp_importapplication",
                    "Update defraimp_importapplication",
                },
                this.dataverse.Calls);
            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal(this.target.Id, updated.Id);
            Assert.Equal("A from source", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Fact]
        public void Invoke_OverwriteFalse_KeepsAnExistingValueAndAddsAMissingOne()
        {
            this.Invoke(this.Inputs(overwrite: false));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A existing", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Fact]
        public void Invoke_ValidInputs_ReturnsNoOutputsAndUsesTheServiceOfTheExecutingUser()
        {
            var output = this.Invoke(this.Inputs(overwrite: true));

            Assert.Empty(output);
            this.Runtime.Factory.Verify(factory => factory.CreateOrganizationService(this.Runtime.UserId), Moq.Times.Once());
        }

        [Theory]
        [InlineData(SourceInput)]
        [InlineData(TargetInput)]
        [InlineData(ResourceInput)]
        [InlineData(OverwriteInput)]
        public void Invoke_InputLeftOut_FailsAndCallsNothing(string omitted)
        {
            var inputs = this.Inputs(overwrite: true);
            inputs.Remove(omitted);

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_SourceInputIsNull_FailsAndCallsNothing()
        {
            var inputs = this.Inputs(overwrite: true);
            inputs[SourceInput] = null;

            this.AssertInvokeFailsWithoutCallingService<ArgumentException>(inputs);
            Assert.Empty(this.dataverse.Calls);
        }

        private IDictionary<string, object> Inputs(bool overwrite)
        {
            return new Dictionary<string, object>
            {
                { SourceInput, this.source },
                { TargetInput, this.target },
                { ResourceInput, this.resource },
                { OverwriteInput, overwrite },
            };
        }
    }
}
