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

    // The full set of cases for the match mapping logic. It was written through the PopulateImportRecordFromITAHC
    // activity before the migration, and moved here one case for one case with the names kept apart from the prefix,
    // because the service is called directly. The service is built with the real field mapper, so these cases cover the
    // whole of the shared logic. The activities keep a short set that proves they are wired to it.
    public sealed class ImportRecordPopulatorTests
    {
        private readonly Mock<IOrganizationService> service = new Mock<IOrganizationService>(MockBehavior.Strict);
        private readonly EntityReference matchRecord = new EntityReference("defraimp_matchrecord", Guid.NewGuid());
        private readonly EntityReference source = new EntityReference("defraimp_itahc", Guid.NewGuid());
        private readonly EntityReference target = new EntityReference("defraimp_importapplication", Guid.NewGuid());
        private readonly EntityReference resource = new EntityReference("webresource", Guid.NewGuid());
        private readonly FieldMappingDataverse dataverse;
        private readonly ImportRecordPopulator populator;

        public ImportRecordPopulatorTests()
        {
            this.dataverse = new FieldMappingDataverse(this.service);
            this.dataverse.AddResource(this.resource, FieldMappingTestData.MatchMappings());
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(true));

            var sourceValues = new Dictionary<string, object>();
            foreach (var section in new[] { FieldMappingTestData.Generic }.Concat(FieldMappingTestData.Sections))
            {
                sourceValues[FieldMappingTestData.SourceField(section)] = section + " from source";
            }

            this.dataverse.AddRecord(this.source, sourceValues);
            this.dataverse.AddRecord(this.target, new Dictionary<string, object> { { FieldMappingTestData.TargetField(FieldMappingTestData.Generic), "Generic existing" } });
            this.populator = new ImportRecordPopulator(this.service.Object, new RecordFieldMapper(this.service.Object));
        }

        [Fact]
        public void Constructor_NullArgument_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new ImportRecordPopulator(null, new RecordFieldMapper(this.service.Object)));
            Assert.Throws<ArgumentNullException>(() => new ImportRecordPopulator(this.service.Object, null));
        }

        [Fact]
        public void PopulateFromItahc_ValidInputs_ReadsTheMatchRecordThenTheResourceOnceThenTheSourceThenTheTargetAndUpdatesTheTargetOnce()
        {
            this.PopulateFromItahc(true);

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
        public void PopulateFromItahc_ValidInputs_ReadsTheSixCopyFlagsOfTheMatchRecordAndOnlyTheContentOfTheResource()
        {
            this.PopulateFromItahc(true);

            var matchRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "defraimp_matchrecord");
            Assert.Equal(this.matchRecord.Id, matchRead.Id);
            Assert.Equal(FieldMappingTestData.Flags.OrderBy(flag => flag, StringComparer.Ordinal), matchRead.Columns.OrderBy(column => column, StringComparer.Ordinal));
            var resourceRead = Assert.Single(this.dataverse.Retrievals, read => read.LogicalName == "webresource");
            Assert.Equal(this.resource.Id, resourceRead.Id);
            Assert.Equal(new[] { "content" }, resourceRead.Columns);
        }

        [Fact]
        public void PopulateFromItahc_AllFlagsTrue_MapsTheGenericSectionAndEverySection()
        {
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(true));

            this.PopulateFromItahc(true);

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
        public void PopulateFromItahc_OnlyOneFlagTrue_MapsTheGenericSectionAndThatSectionOnly(int index)
        {
            var flags = this.Flags(false);
            flags[FieldMappingTestData.Flags[index]] = true;
            this.dataverse.AddMatchRecord(this.matchRecord, flags);

            this.PopulateFromItahc(true);

            var section = FieldMappingTestData.Sections[index];
            Assert.Equal(
                new[] { FieldMappingTestData.SourceField(FieldMappingTestData.Generic), FieldMappingTestData.SourceField(section) },
                this.SourceColumnsRead());
            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal(
                new[] { FieldMappingTestData.TargetField(FieldMappingTestData.Generic), FieldMappingTestData.TargetField(section) }.OrderBy(name => name, StringComparer.Ordinal),
                updated.Attributes.Keys.OrderBy(name => name, StringComparer.Ordinal));
            Assert.Equal(section + " from source", updated[FieldMappingTestData.TargetField(section)]);
        }

        [Fact]
        public void PopulateFromItahc_AllFlagsFalse_MapsTheGenericSectionOnly()
        {
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(false));

            this.PopulateFromItahc(true);

            Assert.Equal(new[] { FieldMappingTestData.SourceField(FieldMappingTestData.Generic) }, this.SourceColumnsRead());
        }

        [Fact]
        public void PopulateFromItahc_FlagsNotSet_MapsTheGenericSectionOnly()
        {
            this.dataverse.AddMatchRecord(this.matchRecord, new Dictionary<string, bool>());

            this.PopulateFromItahc(true);

            Assert.Equal(new[] { FieldMappingTestData.SourceField(FieldMappingTestData.Generic) }, this.SourceColumnsRead());
        }

        [Fact]
        public void PopulateFromItahc_OverwriteTrue_ReplacesAnExistingTargetValueAndAddsAMissingOne()
        {
            this.PopulateFromItahc(true);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("Generic from source", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Generic)]);
            Assert.Equal("Consignor from source", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Consignor)]);
        }

        [Fact]
        public void PopulateFromItahc_OverwriteFalse_KeepsAnExistingTargetValueAndAddsAMissingOne()
        {
            this.PopulateFromItahc(false);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("Generic existing", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Generic)]);
            Assert.Equal("Consignor from source", updated[FieldMappingTestData.TargetField(FieldMappingTestData.Consignor)]);
        }

        [Fact]
        public void PopulateFromItahc_ValidInputs_UpdatesTheTargetRecord()
        {
            this.PopulateFromItahc(true);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("defraimp_importapplication", updated.LogicalName);
            Assert.Equal(this.target.Id, updated.Id);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PopulateFromItahc_ResourceContentWithOrWithoutAByteOrderMark_IsDecodedAndMapped(bool withByteOrderMark)
        {
            this.dataverse.AddResource(this.resource, FieldMappingTestData.MatchMappings(), withByteOrderMark);

            this.PopulateFromItahc(true);

            Assert.Single(this.dataverse.Updates);
        }

        [Fact]
        public void PopulateFromItahc_SectionWithTextAndComments_MapsOnlyItsFieldMappings()
        {
            var sections = new Dictionary<string, string>
            {
                { FieldMappingTestData.Consignor, "text<!-- a comment -->" + FieldMappingTestData.Mapping("src_consignor", "dst_consignor") },
            };
            this.dataverse.AddResource(this.resource, FieldMappingTestData.MatchMappings(sections));

            this.PopulateFromItahc(true);

            var updated = Assert.Single(this.dataverse.Updates);
            Assert.Equal("Consignor from source", updated["dst_consignor"]);
        }

        [Fact]
        public void PopulateFromItahc_SectionWithNoFieldMappings_MapsNothingForThatSection()
        {
            var sections = new Dictionary<string, string> { { FieldMappingTestData.Consignor, string.Empty } };
            this.dataverse.AddResource(this.resource, FieldMappingTestData.MatchMappings(sections));

            this.PopulateFromItahc(true);

            Assert.DoesNotContain("src_consignor", this.SourceColumnsRead());
        }

        [Fact]
        public void PopulateFromItahc_MatchRecordReadFails_TheFaultReachesTheCallerUnchangedAndNothingElseIsRead()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The match record could not be read.");
            this.dataverse.FailRetrieveOf("defraimp_matchrecord", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.PopulateFromItahc(true));

            Assert.Same(fault, exception);
            Assert.Equal(new[] { "Retrieve defraimp_matchrecord" }, this.dataverse.Calls);
        }

        [Fact]
        public void PopulateFromItahc_ResourceReadFails_TheFaultReachesTheCallerUnchangedAndNothingIsWritten()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The resource could not be read.");
            this.dataverse.FailRetrieveOf("webresource", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.PopulateFromItahc(true));

            Assert.Same(fault, exception);
            Assert.Equal(new[] { "Retrieve defraimp_matchrecord", "Retrieve webresource" }, this.dataverse.Calls);
        }

        [Fact]
        public void PopulateFromItahc_SourceReadFails_TheFaultReachesTheCallerUnchangedAndNothingIsWritten()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The source could not be read.");
            this.dataverse.FailRetrieveOf("defraimp_itahc", fault);

            var exception = Assert.ThrowsAny<Exception>(() => this.PopulateFromItahc(true));

            Assert.Same(fault, exception);
            Assert.Empty(this.dataverse.Updates);
        }

        [Fact]
        public void PopulateFromItahc_UpdateFails_TheFaultReachesTheCallerUnchanged()
        {
            var fault = new FaultException<OrganizationServiceFault>(new OrganizationServiceFault(), "The target could not be updated.");
            this.dataverse.UpdateFailure = fault;

            var exception = Assert.ThrowsAny<Exception>(() => this.PopulateFromItahc(true));

            Assert.Same(fault, exception);
        }

        // New cases: the match mapping file builder is a unit of its own, and its handling of the two sources is easiest
        // to see without the activities. The sections and flags are covered above through the ITAHC.
        [Fact]
        public void PopulateFromImporterNotification_AllFlagsFalse_MapsTheGenericSectionAndEverySectionFromTheNotification()
        {
            var notification = new EntityReference("defraimp_importernotification", Guid.NewGuid());
            this.dataverse.AddRecord(notification, new Dictionary<string, object>());
            this.dataverse.AddMatchRecord(this.matchRecord, this.Flags(false));

            this.populator.PopulateFromImporterNotification(this.matchRecord, notification, this.target, this.resource, true);

            var read = Assert.Single(this.dataverse.Retrievals, value => value.LogicalName == "defraimp_importernotification");
            Assert.Equal(
                new[] { FieldMappingTestData.Generic }.Concat(FieldMappingTestData.Sections).Select(FieldMappingTestData.SourceField),
                read.Columns);
        }

        [Fact]
        public void MatchMappingXml_FlagTrueForTheItahcAndFalseForTheNotification_GivesEachSourceItsOwnSections()
        {
            var matchRecord = new Defra.Imports.Dataverse.Model.defraimp_matchrecord { defraimp_CopyConsignorFrom = true, defraimp_CopyConsigneeFrom = false };
            var mappings = FieldMappingTestData.MatchMappings();

            var itahc = new FieldMappingConfigParser().ParseMappingConfig(MatchMappingXml.ForItahc(matchRecord, mappings));
            var notification = new FieldMappingConfigParser().ParseMappingConfig(MatchMappingXml.ForImporterNotification(matchRecord, mappings));

            Assert.Equal(new[] { "src_generic", "src_consignor" }, itahc.Keys);
            Assert.Equal(new[] { "src_generic", "src_consignee" }, notification.Keys);
        }

        private void PopulateFromItahc(bool overwrite)
        {
            this.populator.PopulateFromItahc(this.matchRecord, this.source, this.target, this.resource, overwrite);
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
    }
}
