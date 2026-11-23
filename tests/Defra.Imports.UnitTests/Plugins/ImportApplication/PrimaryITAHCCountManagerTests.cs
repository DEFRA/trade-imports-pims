namespace Defra.Imports.UnitTests.Plugins.ImportApplication
{
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Plugins.ImportApplication;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Microsoft.Xrm.Sdk;

    // Characterises the plug-in through IPlugin.Execute, so that the same cases run before and after its migration.
    // It counts the applications of a place of origin that have a primary ITAHC, when TRACES is on.
    public sealed class PrimaryITAHCCountManagerTests : PrimaryRecordCounterTestsBase<PrimaryITAHCCountManager>
    {
        protected override bool CountsWhenTracesAreEnabled => true;

        protected override void SetPrimaryRecord(defraimp_importapplication application, bool present)
        {
            if (present)
            {
                application.defraimp_PrimaryITAHCId = new EntityReference(defraimp_itahc.EntityLogicalName, System.Guid.NewGuid());
            }
        }
    }
}
