namespace Defra.Imports.UnitTests.Plugins.ImportApplication
{
    using Defra.Imports.Dataverse.Model;
    using Defra.Imports.Plugins.ImportApplication;
    using Defra.Imports.UnitTests.PlaceOfOrigin;
    using Microsoft.Xrm.Sdk;

    // Characterises the plug-in through IPlugin.Execute, so that the same cases run before and after its migration.
    // It counts the applications of a place of origin that have a primary importer notification, when TRACES is off.
    public sealed class ImporterNotificationCountManagerTests : PrimaryRecordCounterTestsBase<ImporterNotificationCountManager>
    {
        protected override bool CountsWhenTracesAreEnabled => false;

        protected override void SetPrimaryRecord(defraimp_importapplication application, bool present)
        {
            if (present)
            {
                application.defraimp_PrimaryImporterNotificationId = new EntityReference(defraimp_ImporterNotification.EntityLogicalName, System.Guid.NewGuid());
            }
        }
    }
}
