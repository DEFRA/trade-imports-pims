namespace Defra.Imports.UnitTests.Plugins.ImporterNotification
{
    using System;
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Infrastructure.Plugins;
    using Defra.Imports.UnitTests.Plugins.DevolvedOffices;
    using Defra.Imports.UnitTests.Support;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Query;
    using Moq;
    using Xunit;
    using NotificationPopulateDevolvedOffice = Defra.Imports.Plugins.ImporterNotification.PopulateDevolvedOffice;

    // Characterises the importer notification PopulateDevolvedOffice through the plug-in. It shares its logic with the
    // ITAHC plug-in, whose tests hold the full set of cases, so this is the short set: one case for each difference
    // between the two (the table it acts on and the postcode attribute it reads), and a success and a failure case.
    public sealed class PopulateDevolvedOfficeTests : PluginTestBase<NotificationPopulateDevolvedOffice>
    {
        private const string PostcodeField = "defraimp_placeofdestinationaddresspostalzipcode";
        private const string ItahcPostcodeField = "defraimp_placeofdestinationaddresspostcode";
        private const string DevolvedOfficeField = "defraimp_devolvedoffice";

        private readonly Guid notificationId = Guid.NewGuid();
        private readonly Guid unknownOfficeId = Guid.NewGuid();
        private readonly Guid matchedOfficeId = Guid.NewGuid();

        [Theory]
        [InlineData("Create")]
        [InlineData("Update")]
        public void Execute_OnTheRegisteredSteps_SetsTheDevolvedOfficeOfTheMatchingPostcodeRegion(string message)
        {
            var target = this.Notification("SY22 5AA");
            this.ForPreOperation(message, defraimp_ImporterNotification.EntityLogicalName).WithTarget(target);
            var prefixes = this.Runtime.Service.ReturnsPostcodeRegions(DevolvedOfficeServiceExtensions.Region("sy22", this.matchedOfficeId));

            this.Execute();

            Assert.Equal(new[] { "sy22" }, prefixes);
            var office = target.GetAttributeValue<EntityReference>(DevolvedOfficeField);
            Assert.Equal(this.matchedOfficeId, office.Id);
            Assert.Equal(DevolvedOfficeServiceExtensions.TeamLogicalName, office.LogicalName);
            this.Runtime.Service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        [Fact]
        public void Execute_WithAnUnknownPostcode_SetsTheUnknownDevolvedOffice()
        {
            var target = this.Notification("FAKEPOSTCODE");
            this.ForPreOperation("Create", defraimp_ImporterNotification.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsPostcodeRegions();
            var queries = this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
            var condition = Assert.Single(Assert.Single(queries).GetAllConditions());
            Assert.Equal("defraimp_unknown_devolved_office_id", Assert.Single(condition.Values));
            this.Runtime.Service.VerifyQueried(defraimp_postcoderegion.EntityLogicalName, Times.Exactly(4));
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        // The importer notification holds the postcode in a different attribute from the ITAHC and DOCOM, and only that
        // attribute is read.
        [Fact]
        public void Execute_WithOnlyTheItahcPostcodeAttribute_ReadsNoPostcodeRegionAndSetsTheUnknownOffice()
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, this.notificationId);
            target[ItahcPostcodeField] = "SY22 5AA";
            this.ForPreOperation("Create", defraimp_ImporterNotification.EntityLogicalName).WithTarget(target);
            this.Runtime.Service.ReturnsUnknownDevolvedOffice(this.unknownOfficeId.ToString());

            this.Execute();

            Assert.Equal(this.unknownOfficeId, target.GetAttributeValue<EntityReference>(DevolvedOfficeField).Id);
            this.Runtime.Service.VerifyQueried(defraexp_configurationparameter.EntityLogicalName, Times.Once());
            this.Runtime.Service.VerifyNoOtherCalls();
        }

        // The importer notification plug-in acts on importer notifications only. An ITAHC or DOCOM is not supported.
        [Theory]
        [InlineData(defraimp_itahc.EntityLogicalName)]
        [InlineData(defraimp_docom.EntityLogicalName)]
        public void Execute_OnAnEntityOtherThanAnImporterNotification_ThrowsInvalidPluginExecutionWithoutReadingOrWriting(string entityName)
        {
            var target = new Entity(entityName, this.notificationId);
            target[PostcodeField] = "SY22 5AA";
            this.ForPreOperation("Create", entityName).WithTarget(target);

            this.AssertExecuteFailsWithoutCallingService();
            Assert.False(target.Contains(DevolvedOfficeField));
        }

        [Fact]
        public void Execute_WhenAPostcodeRegionReadFails_SurfacesTheFailureAndLeavesTheTargetAlone()
        {
            var target = this.Notification("SY22 5AA");
            this.ForPreOperation("Create", defraimp_ImporterNotification.EntityLogicalName).WithTarget(target);
            this.Runtime.Service
                .Setup(service => service.RetrieveMultiple(It.IsAny<QueryBase>()))
                .Throws(new InvalidOperationException("The read failed."));
            this.Runtime.Service
                .Setup(service => service.Execute(It.IsAny<OrganizationRequest>()))
                .Throws(new InvalidOperationException("The read failed."));

            var exception = Assert.ThrowsAny<Exception>(this.Execute);

            Assert.Contains("The read failed.", exception.ToString());
            Assert.False(target.Contains(DevolvedOfficeField));
        }

        // Step-contract cases: added with the migration, which introduced the check. The legacy plug-in ran in any step.
        [Fact]
        public void Execute_WhenTheTargetIsMissing_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            this.ForPreOperation("Create", defraimp_ImporterNotification.EntityLogicalName).WithoutTarget();

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_UnsupportedMessage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());
            target[PostcodeField] = "G1 1BX";
            this.ForPreOperation("Delete", defraimp_ImporterNotification.EntityLogicalName).WithTarget(target);

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_PostOperationStage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            var target = new Entity(defraimp_ImporterNotification.EntityLogicalName, Guid.NewGuid());
            target[PostcodeField] = "G1 1BX";
            this.Runtime.ForStep("Create", defraimp_ImporterNotification.EntityLogicalName, PluginStages.PostOperation, PluginModes.Synchronous).WithTarget(target);

            this.AssertExecuteFailsWithoutCallingService();
        }

        private PluginRuntime ForPreOperation(string message, string entityName)
        {
            return this.Runtime.ForStep(message, entityName, PluginStages.PreOperation, PluginModes.Synchronous);
        }

        private defraimp_ImporterNotification Notification(string postcode)
        {
            return new defraimp_ImporterNotification { Id = this.notificationId, defraimp_placeofdestinationaddresspostalzipcode = postcode };
        }
    }
}
