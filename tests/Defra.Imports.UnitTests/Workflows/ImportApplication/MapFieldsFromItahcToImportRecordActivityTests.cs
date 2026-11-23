namespace Defra.Imports.UnitTests.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.ServiceModel;
    using System.Xml;
    using Defra.Imports.UnitTests.Support;
    using Defra.Imports.UnitTests.Workflows.FieldMapping;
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
        public void Invoke_ValidInputs_ReadsOnlyTheContentOfTheResource()
        {
            this.Invoke(this.Inputs());

            var reads = this.dataverse.Retrievals.Where(read => read.LogicalName == "webresource").ToList();
            Assert.Equal(2, reads.Count);
            Assert.All(reads, read => Assert.Equal(this.resource.Id, read.Id));
            Assert.All(reads, read => Assert.Equal(new[] { "content" }, read.Columns));
        }

        [Fact]
        public void Invoke_ValidInputs_ReadsTheMappedColumnsOfTheSourceAndOfTheTarget()
        {
            this.Invoke(this.Inputs());

            var sourceRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_itahc");
            Assert.Equal(this.source.Id, sourceRead.Id);
            Assert.Equal(new[] { "src_a", "src_b" }, sourceRead.Columns);
            var targetRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_importapplication");
            Assert.Equal(this.target.Id, targetRead.Id);
            Assert.Equal(new[] { "dst_a", "dst_b" }, targetRead.Columns);
        }

        [Fact]
        public void Invoke_OverwriteTrue_ReplacesAnExistingTargetValueAndAddsAMissingOne()
        {
            this.Invoke(this.Inputs(overwrite: true));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A from source", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Fact]
        public void Invoke_OverwriteFalse_KeepsAnExistingTargetValueAndAddsAMissingOne()
        {
            this.Invoke(this.Inputs(overwrite: false));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A existing", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Invoke_ValidInputs_UpdatesTheTargetRecordWithOnlyTheMappedColumns(bool overwrite)
        {
            this.Invoke(this.Inputs(overwrite: overwrite));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("defraimp_importapplication", updated.LogicalName);
            Assert.Equal(this.target.Id, updated.Id);
            Assert.Equal(new[] { "dst_a", "dst_b" }, updated.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void Invoke_SourceHoldsNoValueForAMappedField_LeavesTheTargetValueAlone()
        {
            var sparseSource = new EntityReference("defraimp_itahc", Guid.NewGuid());
            this.dataverse.AddRecord(sparseSource, new Dictionary<string, object> { { "src_b", "B from source" } });

            this.Invoke(this.Inputs(source: sparseSource, overwrite: true));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A existing", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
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

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Invoke_ResourceContentWithOrWithoutAByteOrderMark_IsDecodedAndMapped(bool withByteOrderMark)
        {
            this.dataverse.AddResource(this.resource, FieldMappingTestData.Mappings("src_a", "dst_a"), withByteOrderMark);

            this.Invoke(this.Inputs());

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A from source", updated["dst_a"]);
            Assert.False(updated.Contains("dst_b"));
        }

        [Fact]
        public void Invoke_ResourceWithNoContent_ReadsTheResourceOnceAndDoesNothingElse()
        {
            this.dataverse.AddResourceWithoutContent(this.resource);

            this.Invoke(this.Inputs());

            Assert.Equal(new[] { "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_ResourceWithEmptyContent_ReadsTheResourceTwiceAndDoesNothingElse()
        {
            this.dataverse.AddResourceWithRawContent(this.resource, string.Empty);

            this.Invoke(this.Inputs());

            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_MappingWithNoFieldMappings_ReadsTheResourceTwiceAndDoesNothingElse()
        {
            this.dataverse.AddResource(this.resource, "<FieldMappings></FieldMappings>");

            this.Invoke(this.Inputs());

            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_MappingThatIsNotWellFormed_FailsAfterReadingTheResourceAndWritesNothing()
        {
            this.dataverse.AddResource(this.resource, "<FieldMappings><FieldMapping");

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => inner is XmlException);
            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_ResourceReadFails_TheFaultReachesTheCallerUnchangedAndNothingElseIsRead()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The resource could not be read.");
            this.dataverse.FailRetrieveOf("webresource", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, fault));
            Assert.Equal(new[] { "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_SourceReadFails_TheFaultReachesTheCallerUnchangedAndNothingIsWritten()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The source could not be read.");
            this.dataverse.FailRetrieveOf("defraimp_itahc", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, fault));
            Assert.Empty(this.dataverse.Updates);
            Assert.DoesNotContain("Retrieve defraimp_importapplication", this.dataverse.Calls);
        }

        [Fact]
        public void Invoke_TargetReadFails_TheFaultReachesTheCallerUnchangedAndNothingIsWritten()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The target could not be read.");
            this.dataverse.FailRetrieveOf("defraimp_importapplication", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => ReferenceEquals(inner, fault));
            Assert.Empty(this.dataverse.Updates);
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

        // Suspected defect, preserved: the mapping is not checked against the reference targets declared on the
        // arguments, so any table named by a reference is read and updated. Delete this test when that is decided.
        [Fact]
        public void Invoke_ReferencesToOtherTables_ReadAndUpdateTheTablesThatTheReferencesName()
        {
            var otherSource = new EntityReference("account", Guid.NewGuid());
            var otherTarget = new EntityReference("contact", Guid.NewGuid());
            this.dataverse.AddRecord(otherSource, new Dictionary<string, object> { { "src_a", "A from account" } });
            this.dataverse.AddRecord(otherTarget, new Dictionary<string, object>());

            this.Invoke(this.Inputs(source: otherSource, target: otherTarget));

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("contact", updated.LogicalName);
            Assert.Equal("A from account", updated["dst_a"]);
        }

        // Suspected defect, preserved: a source field that is mapped twice fails the whole mapping. Delete this test
        // when that is decided.
        [Fact]
        public void Invoke_SourceFieldMappedTwice_FailsAfterReadingTheResourceAndWritesNothing()
        {
            this.dataverse.AddResource(this.resource, FieldMappingTestData.Mappings("src_a", "dst_a", "src_a", "dst_b"));

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => inner is ArgumentException);
            Assert.Empty(this.dataverse.Updates);
            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
        }

        // Suspected defect, preserved: a field mapping with no target attribute fails with a null reference. Delete
        // this test when that is decided.
        [Fact]
        public void Invoke_FieldMappingWithNoTargetAttribute_FailsAndWritesNothing()
        {
            this.dataverse.AddResource(this.resource, "<FieldMappings><FieldMapping mapfrom=\"src_a\" /></FieldMappings>");

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => inner is NullReferenceException);
            Assert.Empty(this.dataverse.Updates);
        }

        // Suspected defect, preserved: content that is not base 64 fails with a format error. Delete this test when
        // that is decided.
        [Fact]
        public void Invoke_ResourceContentThatIsNotBase64_FailsAndWritesNothing()
        {
            this.dataverse.AddResourceWithRawContent(this.resource, "This is not base 64!");

            var exception = Assert.ThrowsAny<Exception>(() => this.Invoke(this.Inputs()));

            Assert.Contains(exception.Flatten(), inner => inner is FormatException);
            Assert.Empty(this.dataverse.Updates);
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
