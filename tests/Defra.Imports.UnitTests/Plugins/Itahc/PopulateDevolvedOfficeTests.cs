namespace Defra.Imports.UnitTests.Plugins.Itahc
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
    using ItahcPopulateDevolvedOffice = Defra.Imports.Plugins.Itahc.PopulateDevolvedOffice;

    // Tests the ITAHC PopulateDevolvedOffice through the plug-in. It acts on ITAHCs and DOCOMs, reading the postcode
    // from defraimp_placeofdestinationaddresspostcode. It was the primary entry point of work package WP-04, and its full
    // set of cases proved the migration. Those cases now live in DevolvedOfficeResolverTests, beside the logic they
    // cover, and the handler tests hold the cases about the Target. What remains proves that the plug-in is wired to
    // them: the success case on each table and message, the failure cases, and the step contract.
    public sealed class PopulateDevolvedOfficeTests : PluginTestBase<ItahcPopulateDevolvedOffice>
    {
        private const string PostcodeField = "defraimp_placeofdestinationaddresspostcode";
        private const string DevolvedOfficeField = "defraimp_devolvedoffice";

        private readonly Guid recordId = Guid.NewGuid();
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
            this.ForPreOperation("Create", defraimp_itahc.EntityLogicalName).WithoutTarget();

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_UnsupportedMessage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, Guid.NewGuid());
            target[PostcodeField] = "G1 1BX";
            this.ForPreOperation("Delete", defraimp_itahc.EntityLogicalName).WithTarget(target);

            this.AssertExecuteFailsWithoutCallingService();
        }

        [Fact]
        public void Execute_PostOperationStage_ThrowsInvalidPluginExecutionWithoutCallingTheService()
        {
            var target = new Entity(defraimp_itahc.EntityLogicalName, Guid.NewGuid());
            target[PostcodeField] = "G1 1BX";
            this.Runtime.ForStep("Create", defraimp_itahc.EntityLogicalName, PluginStages.PostOperation, PluginModes.Synchronous).WithTarget(target);

            this.AssertExecuteFailsWithoutCallingService();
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
    }
}
