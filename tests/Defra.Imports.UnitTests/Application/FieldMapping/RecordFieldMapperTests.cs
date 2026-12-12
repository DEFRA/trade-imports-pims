namespace Defra.Imports.UnitTests.Application.FieldMapping
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.ServiceModel;
    using Defra.Imports.Application.FieldMapping;
    using Defra.Imports.UnitTests.FieldMapping;
    using Microsoft.Xrm.Sdk;
    using Moq;
    using Xunit;

    // The full set of cases for the field mapping logic. It was written through the MapFieldsFromItahcToImportRecord
    // activity before the migration, and moved here one case for one case with the names kept apart from the prefix,
    // because the service is called directly. The activity keeps a short set that proves it is wired to this logic.
    public sealed class RecordFieldMapperTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly EntityReference source = new EntityReference("defraimp_itahc", Guid.NewGuid());
        private readonly EntityReference target = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference resource = new EntityReference("webresource", Guid.NewGuid());
        private readonly FieldMappingDataverse dataverse;
        private readonly RecordFieldMapper mapper;

        public RecordFieldMapperTests()
        {
            this.dataverse = new FieldMappingDataverse(this.service);
            this.dataverse.AddResource(this.resource, FieldMappingTestData.Mappings("src_a", "dst_a", "src_b", "dst_b"));
            this.dataverse.AddRecord(this.source, new Dictionary<string, object> { { "src_a", "A from source" }, { "src_b", "B from source" }, { "src_unmapped", "Not mapped" } });
            this.dataverse.AddRecord(this.target, new Dictionary<string, object> { { "dst_a", "A existing" }, { "dst_unmapped", "Not retrieved" } });
            this.mapper = new RecordFieldMapper(this.service.Object);
        }

        [Fact]
        public void Constructor_NullService_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new RecordFieldMapper(null));
        }

        [Fact]
        public void MapUsingWebResource_ValidInputs_ReadsTheResourceTwiceThenTheSourceThenTheTargetAndUpdatesTheTargetOnce()
        {
            this.MapUsingWebResource(true);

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
        public void MapUsingWebResource_ValidInputs_ReadsOnlyTheContentOfTheResource()
        {
            this.MapUsingWebResource(true);

            var reads = this.dataverse.Retrievals.Where(read => read.LogicalName == "webresource").ToList();
            Assert.Equal(2, reads.Count);
            Assert.All(reads, read => Assert.Equal(this.resource.Id, read.Id));
            Assert.All(reads, read => Assert.Equal(new[] { "content" }, read.Columns));
        }

        [Fact]
        public void MapUsingWebResource_ValidInputs_ReadsTheMappedColumnsOfTheSourceAndOfTheTarget()
        {
            this.MapUsingWebResource(true);

            var sourceRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_itahc");
            Assert.Equal(this.source.Id, sourceRead.Id);
            Assert.Equal(new[] { "src_a", "src_b" }, sourceRead.Columns);
            var targetRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_importapplication");
            Assert.Equal(this.target.Id, targetRead.Id);
            Assert.Equal(new[] { "dst_a", "dst_b" }, targetRead.Columns);
        }

        [Fact]
        public void MapUsingWebResource_OverwriteTrue_ReplacesAnExistingTargetValueAndAddsAMissingOne()
        {
            this.MapUsingWebResource(true);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A from source", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Fact]
        public void MapUsingWebResource_OverwriteFalse_KeepsAnExistingTargetValueAndAddsAMissingOne()
        {
            this.MapUsingWebResource(false);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A existing", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void MapUsingWebResource_ValidInputs_UpdatesTheTargetRecordWithOnlyTheMappedColumns(bool overwrite)
        {
            this.MapUsingWebResource(overwrite);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("defraimp_importapplication", updated.LogicalName);
            Assert.Equal(this.target.Id, updated.Id);
            Assert.Equal(new[] { "dst_a", "dst_b" }, updated.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
        }

        [Fact]
        public void MapUsingWebResource_SourceHoldsNoValueForAMappedField_LeavesTheTargetValueAlone()
        {
            var sparseSource = new EntityReference("defraimp_itahc", Guid.NewGuid());
            this.dataverse.AddRecord(sparseSource, new Dictionary<string, object> { { "src_b", "B from source" } });

            this.mapper.MapUsingWebResource(sparseSource, this.target, this.resource, true);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A existing", updated["dst_a"]);
            Assert.Equal("B from source", updated["dst_b"]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void MapUsingWebResource_ResourceContentWithOrWithoutAByteOrderMark_IsDecodedAndMapped(bool withByteOrderMark)
        {
            this.dataverse.AddResource(this.resource, FieldMappingTestData.Mappings("src_a", "dst_a"), withByteOrderMark);

            this.MapUsingWebResource(true);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("A from source", updated["dst_a"]);
            Assert.False(updated.Contains("dst_b"));
        }

        [Fact]
        public void MapUsingWebResource_ResourceWithNoContent_ReadsTheResourceOnceAndDoesNothingElse()
        {
            this.dataverse.AddResourceWithoutContent(this.resource);

            this.MapUsingWebResource(true);

            Assert.Equal(new[] { "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void MapUsingWebResource_ResourceWithEmptyContent_ReadsTheResourceTwiceAndDoesNothingElse()
        {
            this.dataverse.AddResourceWithRawContent(this.resource, string.Empty);

            this.MapUsingWebResource(true);

            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void MapUsingWebResource_MappingWithNoFieldMappings_ReadsTheResourceTwiceAndDoesNothingElse()
        {
            this.dataverse.AddResource(this.resource, "<FieldMappings></FieldMappings>");

            this.MapUsingWebResource(true);

            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void MapUsingWebResource_MappingThatIsNotWellFormed_FailsAfterReadingTheResourceAndWritesNothing()
        {
            this.dataverse.AddResource(this.resource, "<FieldMappings><FieldMapping");

            Assert.ThrowsAny<Exception>(() => this.MapUsingWebResource(true));

            Assert.Equal(new[] { "Retrieve webresource", "Retrieve webresource" }, this.dataverse.Calls);
            Assert.Empty(this.dataverse.Updates);
        }

        [Fact]
        public void MapUsingWebResource_ResourceReadFails_TheFaultReachesTheCallerUnchangedAndNothingElseIsRead()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The resource could not be read.");
            this.dataverse.FailRetrieveOf("webresource", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.MapUsingWebResource(true));

            Assert.Same(fault, exception);
            Assert.Equal(new[] { "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void MapUsingWebResource_SourceReadFails_TheFaultReachesTheCallerUnchangedAndNothingIsWritten()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The source could not be read.");
            this.dataverse.FailRetrieveOf("defraimp_itahc", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.MapUsingWebResource(true));

            Assert.Same(fault, exception);
            Assert.Empty(this.dataverse.Updates);
            Assert.DoesNotContain("Retrieve defraimp_importapplication", this.dataverse.Calls);
        }

        [Fact]
        public void MapUsingWebResource_TargetReadFails_TheFaultReachesTheCallerUnchangedAndNothingIsWritten()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The target could not be read.");
            this.dataverse.FailRetrieveOf("defraimp_importapplication", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.MapUsingWebResource(true));

            Assert.Same(fault, exception);
            Assert.Empty(this.dataverse.Updates);
        }

        [Fact]
        public void MapUsingWebResource_UpdateFails_TheFaultReachesTheCallerUnchanged()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The target could not be updated.");
            this.dataverse.UpdateFailure = fault;

            var exception = Assert.ThrowsAny<Exception>(() => this.MapUsingWebResource(true));

            Assert.Same(fault, exception);
        }

        // New cases: MapUsingXml is the part of the logic that the match record activities reach without a web resource
        // read, and the entry points of the other activities cannot pass it an empty file.
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void MapUsingXml_NullOrEmptyText_ReadsAndWritesNothing(string mappingXml)
        {
            this.mapper.MapUsingXml(this.source, this.target, mappingXml, true);

            Assert.Empty(this.dataverse.Calls);
        }

        [Fact]
        public void MapUsingXml_TwoMappingsToOneTargetColumn_ReadsTheTargetColumnOnce()
        {
            var xml = FieldMappingTestData.Mappings("src_a", "dst_a", "src_b", "dst_a");

            this.mapper.MapUsingXml(this.source, this.target, xml, true);

            var targetRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_importapplication");
            Assert.Equal(new[] { "dst_a" }, targetRead.Columns);
            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("B from source", updated["dst_a"]);
        }

        private void MapUsingWebResource(bool overwrite)
        {
            this.mapper.MapUsingWebResource(this.source, this.target, this.resource, overwrite);
        }
    }
}
