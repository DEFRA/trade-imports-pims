namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.ServiceModel;
    using Defra.Imports.UnitTests.FieldMapping;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.Workflows.ImportApplication;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;
    using Moq;
    using Xunit;

    // Characterises the field mapping logic through its primary entry point, so that the same cases run before and
    // after the migration. The other three activities that share the logic have a short set each. After the migration
    // the full set of cases that concern the logic moves to the application service's tests.
    public sealed class MapFieldsFromItahcToImportRecordActivityTests : WorkflowActivityTestBase<MapFieldsFromItahcToImportRecord>
    {
        private const string SourceInput = "ITAHCToMapFrom";
        private const string TargetInput = "ImportRecordToMapTo";
        private const string ResourceInput = "FieldMappingResource";
        private const string OverwriteInput = "OverwriteExistingFields";

        private readonly EntityReference source = new EntityReference("defraimp_itahc", Guid.NewGuid());
        private readonly EntityReference target = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference resource = new EntityReference("webresource", Guid.NewGuid());
        private readonly FieldMappingDataverse dataverse;

        public MapFieldsFromItahcToImportRecordActivityTests()
        {
            this.dataverse = new FieldMappingDataverse(this.Runtime.Service);
            this.dataverse.AddResource(this.resource, FieldMappingTestData.Mappings("src_a", "dst_a", "src_b", "dst_b"));
            this.dataverse.AddRecord(this.source, new Dictionary<string, object> { { "src_a", "A from source" }, { "src_b", "B from source" }, { "src_unmapped", "Not mapped" } });
            this.dataverse.AddRecord(this.target, new Dictionary<string, object> { { "dst_a", "A existing" }, { "dst_unmapped", "Not retrieved" } });
        }

        [Theory]
        [InlineData(SourceInput, typeof(InArgument<EntityReference>), "ITAHC Record to map fields from", "defraimp_itahc")]
        [InlineData(TargetInput, typeof(InArgument<EntityReference>), "Import Record to map fields to", "defraimp_importapplication")]
        [InlineData(ResourceInput, typeof(InArgument<EntityReference>), "Field Mapping XML Web Resource", "webresource")]
        [InlineData(OverwriteInput, typeof(InArgument<bool>), "Overwrite existing fields?", null)]
        public void Activity_Input_IsARequiredArgumentWithItsRegisteredName(string name, Type type, string displayName, string referenceTarget)
        {
            var property = typeof(MapFieldsFromItahcToImportRecord).GetProperty(name);

            Assert.Equal(type, property.PropertyType);
            Assert.NotNull(property.GetCustomAttribute<RequiredArgumentAttribute>());
            Assert.Equal(displayName, property.GetCustomAttribute<InputAttribute>().Name);
            Assert.Equal(referenceTarget, property.GetCustomAttribute<ReferenceTargetAttribute>()?.EntityName);
        }

        [Fact]
        public void Activity_Type_DeclaresOnlyTheFourInputsAndNoOutputs()
        {
            var arguments = typeof(MapFieldsFromItahcToImportRecord)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(property => typeof(Argument).IsAssignableFrom(property.PropertyType))
                .Select(property => property.Name);

            Assert.Equal(
                new[] { SourceInput, TargetInput, ResourceInput, OverwriteInput }.OrderBy(name => name, StringComparer.Ordinal),
                arguments.OrderBy(name => name, StringComparer.Ordinal));
            Assert.DoesNotContain(typeof(MapFieldsFromItahcToImportRecord).GetProperties(), property => property.GetCustomAttribute<OutputAttribute>() != null);
        }

        [Fact]
        public void Invoke_ValidInputs_ReadsTheResourceTwiceThenTheSourceThenTheTargetAndUpdatesTheTargetOnce()
        {
            this.Invoke(this.Inputs());

            Assert.Equal(
                new[]
                {
                    "Retrieve webresource",
                    "Retrieve webresource",
                    "Retrieve defraimp_itahc",
                    "Retrieve defraimp_importapplication",
                    "Update defraimp_importapplication",
                },
                this.dataverse.Calls);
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

        private IDictionary<string, object> Inputs(EntityReference source = null, EntityReference target = null, bool overwrite = true)
        {
            return new Dictionary<string, object>
            {
                { SourceInput, source ?? this.source },
                { TargetInput, target ?? this.target },
                { ResourceInput, this.resource },
                { OverwriteInput, overwrite },
            };
        }
    }
}
