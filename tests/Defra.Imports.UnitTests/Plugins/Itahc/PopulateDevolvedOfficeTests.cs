namespace Defra.Imports.UnitTests.Plugins.Itahc
{
    using System;
    using System.Linq;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.UnitTests.Plugins.DevolvedOffices;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;
    using ItahcPopulateDevolvedOffice = Defra.Imports.Plugins.Itahc.PopulateDevolvedOffice;

    // Characterises the ITAHC PopulateDevolvedOffice through the plug-in, so that the same tests run before and after
    // its migration. It is the primary entry point of work package WP-04: it carries the full set of cases for the shared
    // logic, and the importer notification plug-in carries a short set. It acts on ITAHCs and DOCOMs, reading the
    // postcode from defraimp_placeofdestinationaddresspostcode.
    public sealed class PopulateDevolvedOfficeTests : PluginTestBase<ItahcPopulateDevolvedOffice>
    {
        private const string PostcodeField = "defraimp_placeofdestinationaddresspostcode";
        private const string DevolvedOfficeField = "defraimp_devolvedoffice";

        private readonly Guid recordId = Guid.NewGuid();
        private readonly Guid unknownOfficeId = Guid.NewGuid();
        private readonly Guid matchedOfficeId = Guid.NewGuid();

        [Theory]
        [InlineData("Create", defraimp_itahc.EntityLogicalName)]
        [InlineData("Update", defraimp_itahc.EntityLogicalName)]
        [InlineData("Create", defraimp_docom.EntityLogicalName)]
        [InlineData("Update", defraimp_docom.EntityLogicalName)]
        public void Execute_OnTheRegisteredSteps_SetsTheDevolvedOfficeOfTheMatchingPostcodeRegion(string message, string entityName)
        {
            var target = this.Record(entityName, "SY22 5AA");
            this.ForPreOperation(message, entityName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("sy22", this.matchedOfficeId));

            this.Execute();

            var office = target.GetAttributeValue<EntityReference>(DevolvedOfficeField);
            Assert.Equal(this.matchedOfficeId, office.Id);
            Assert.Equal(DevolvedOfficeServiceExtensions.TeamLogicalName, office.LogicalName);
        }

        [Fact]
        public void Execute_WithAPostcodeOfFourCharacters_ReadsOncePerPrefixLongestFirstUntilOneMatches()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "N4 3AG");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            var prefixes = this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("n", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(new[] { "n43a", "n43", "n4", "n" }, prefixes);
            Assert.Equal(this.matchedOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithAMatchingLongerPrefix_StopsReadingAtTheFirstMatch()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "GU1 1AF");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            var prefixes = this.Runtime.Service.ReturnsPostcodeRegions(
                DevolvedOfficeServiceExtensions.Region("g", Guid.NewGuid()),
                DevolvedOfficeServiceExtensions.Region("gu", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(new[] { "gu11", "gu1", "gu" }, prefixes);
            Assert.Equal(this.matchedOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithAPostcodeWhoseRegionIsOneCharacter_SetsTheDevolvedOfficeOfThatRegion()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "G1 1BX");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(this.matchedOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithAPostcodeAsLongAsTheLongestPrefix_ReadsItOnceAndSetsTheDevolvedOffice()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "SY25");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            var prefixes = this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("sy25", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(new[] { "sy25" }, prefixes);
            Assert.Equal(this.matchedOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithAPostcodeShorterThanTheLongestPrefix_ReadsOnlyThePrefixesItCanFormAndUsesTheUnknownOffice()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "N");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            var prefixes = this.Runtime.Service.ReturnsPostcodeRegions();
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(new[] { "n" }, prefixes);
            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithSpacesAndCapitals_MatchesTheLowerCasePrefixWithSpacesRemoved()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "SY 22 5AA");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            var prefixes = this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("sy22", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(new[] { "sy22" }, prefixes);
            Assert.Equal(this.matchedOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithAnUnknownPostcode_SetsTheUnknownDevolvedOfficeAsATeamReference()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "FAKEPOSTCODE");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions();
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            var office = target.GetAttributeValue<EntityReference>(DevolvedOfficeField);
            Assert.Equal(this.unknownOfficeId, office.Id);
            Assert.Equal(DevolvedOfficeServiceExtensions.TeamLogicalName, office.LogicalName);
        }

        [Fact]
        public void Execute_WithAnUnknownPostcode_ReadsTheUnknownOfficeByItsConfigurationKeyOnce()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, "FAKEPOSTCODE"));
            this.Runtime.Service.ReturnsPostcodeRegions();
            var queries = this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            var condition = Assert.Single(Assert.Single(queries).GetAllConditions());
            Assert.Equal(defraexp_configurationparameter.Fields.defraexp_Key, condition.AttributeName);
            Assert.Equal(ConditionOperator.Equal, condition.Operator);
            Assert.Equal("defraimp_unknown_devolved_office_id", Assert.Single(condition.Values));
        }

        [Fact]
        public void Execute_WithAMatch_ReadsPostcodeRegionsOnlyAndWritesNothing()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, "G1 1BX"));
            this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            this.Execute();

            this.Runtime.Service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Exactly(4));
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithNoMatch_ReadsTheUnknownOfficeAfterThePostcodeRegionsAndWritesNothing()
        {
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(this.Record(defraimp_itahc.EntityLogicalName, "FAKEPOSTCODE"));
            this.Runtime.Service.ReturnsPostcodeRegions();
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            this.Runtime.Service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Exactly(4));
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAMatch_ChangesOnlyTheDevolvedOfficeOfTheTarget()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "G1 1BX");
            target["defraimp_name"] = "ITAHC";
            var before = target.Attributes.Keys.ToList();
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(
                before.Concat(new[] { DevolvedOfficeField }).OrderBy(key => key, StringComparer.Ordinal),
                target.Attributes.Keys.OrderBy(key => key, StringComparer.Ordinal));
            Assert.Equal("G1 1BX", target[PostcodeField]);
            Assert.Equal("ITAHC", target["defraimp_name"]);
        }

        [Fact]
        public void Execute_WithAnExistingDevolvedOffice_ReplacesItWithTheMatch()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "G1 1BX");
            target[DevolvedOfficeField] = new EntityReference(DevolvedOfficeServiceExtensions.TeamLogicalName, Guid.NewGuid());
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(this.matchedOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithAnExistingDevolvedOfficeAndNoMatch_ReplacesItWithTheUnknownOffice()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "FAKEPOSTCODE");
            target[DevolvedOfficeField] = new EntityReference(DevolvedOfficeServiceExtensions.TeamLogicalName, Guid.NewGuid());
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions();
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
        }

        [Fact]
        public void Execute_WithANullPostcode_ReadsNoPostcodeRegionAndSetsTheUnknownOffice()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.recordId);
            target[PostcodeField] = null;
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.True(target.Contains(DevolvedOfficeField));
            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithNoPostcodeOnTheTarget_ReadsNoPostcodeRegionAndSetsTheUnknownOffice()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.recordId);
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Execute_WithAPostcodeThatIsEmptyOnceSpacesAreRemoved_ReadsNoPostcodeRegionAndSetsTheUnknownOffice(string postcode)
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, postcode);
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAPostcodeThatIsNotAString_ReadsNoPostcodeRegionAndSetsTheUnknownOffice()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, this.recordId);
            target[PostcodeField] = 42;
            this.ForPreOperation("Update", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithALateBoundTarget_SetsTheDevolvedOfficeOnTheTarget()
        {
            var target = new Entity(defraimp_docom.EntityLogicalName, this.recordId);
            target[PostcodeField] = "G1 1BX";
            this.ForPreOperation("Create", defraimp_docom.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId));

            this.Execute();

            var office = Assert.IsType<EntityReference>(target[DevolvedOfficeField]);
            Assert.Equal(this.matchedOfficeId, office.Id);
        }

        [Theory]
        [InlineData("account")]
        [InlineData(defraimp_ImporterNotification.EntityLogicalName)]
        public void Execute_OnAnUnsupportedEntity_ThrowsInvalidPluginExecutionWithoutReadingOrWriting(string entityName)
        {
            var target = new Entity(entityName, this.recordId);
            target[PostcodeField] = "G1 1BX";
            this.ForPreOperation("Create", entityName).WithTarget(target);

            this.AssertExecuteFailsWithoutCallingService();
            Assert.False(target.Contains(DevolvedOfficeField));
        }

        [Fact]
        public void Execute_WhenAPostcodeRegionReadFails_SurfacesTheFailureAndLeavesTheTargetAlone()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "G1 1BX");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.FailEveryRead();

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The read failed.", exception.ToString());
            Assert.False(target.Contains(DevolvedOfficeField));
        }

        // Suspected defect: a postcode region without a devolved office sets the attribute to null on the Target
        // instead of falling back to the unknown office. Delete this test deliberately when the defect is fixed.
        [Fact]
        public void Execute_WithAMatchingRegionThatHasNoDevolvedOffice_SetsTheAttributeToNull()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "G1 1BX");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            var region = DevolvedOfficeServiceExtensions.Region("g", this.matchedOfficeId);
            region.defraimp_DevolvedOffice = null;
            this.Runtime.Service.ReturnsPostcodeRegions(region);

            this.Execute();

            Assert.True(target.Contains(DevolvedOfficeField));
            Assert.Null(target[DevolvedOfficeField]);
            this.Runtime.Service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Exactly(4));
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        // Suspected defect: a missing unknown office setting fails, with a null argument, after the reads. The Target
        // is left without a devolved office. Delete this test deliberately when the defect is fixed.
        [Fact]
        public void Execute_WithNoUnknownOfficeSetting_FailsAndLeavesTheTargetAlone()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "FAKEPOSTCODE");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions();
            this.Runtime.Service.ReturnsRecords(defraexp_configurationparameter.EntityLogicalName);

            Assert.ThrowsAny<Exception>(this.Execute);

            Assert.False(target.Contains(DevolvedOfficeField));
        }

        // Suspected defect: an unknown office setting that is not a GUID fails with a format error. Delete this test
        // deliberately when the defect is fixed.
        [Fact]
        public void Execute_WithAnUnknownOfficeSettingThatIsNotAGuid_FailsAndLeavesTheTargetAlone()
        {
            var target = this.Record(defraimp_itahc.EntityLogicalName, "FAKEPOSTCODE");
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions();
            this.Runtime.Service.ReturnsUnknownDevolvedOffice("not-a-guid");

            Assert.ThrowsAny<Exception>(this.Execute);

            Assert.False(target.Contains(DevolvedOfficeField));
        }

        private PluginRuntime ForPreOperation(string message, string entityName)
        {
            return this.Runtime.ForStep(message, entityName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private Entity Record(string entityName, string postcode)
        {
            return entityName == defraimp_itahc.EntityLogicalName
                ? new defraimp_itahc { Id = this.recordId, defraimp_PlaceOfDestinationAddressPostcode = postcode }
                : (Entity)new defraimp_docom { Id = this.recordId, defraimp_PlaceOfDestinationAddressPostcode = postcode };
        }

        private void FailEveryRead()
        {
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(new InvalidOperationException("The read failed."));
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<OrganizationRequest>()))
                .Throws(new InvalidOperationException("The read failed."));
        }
    }
}
