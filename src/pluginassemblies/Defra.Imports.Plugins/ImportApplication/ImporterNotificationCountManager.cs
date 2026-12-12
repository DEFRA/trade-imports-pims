namespace Defra.Imports.Plugins.ImportApplication
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Keeps the count of applications of a place of origin that have a primary importer notification up to date,
    /// when the TRACES setting is off. The class name is retained for the registered steps;
    /// <see cref="ImporterNotificationCountManagerHandler"/> adapts them and the shared application service does the
    /// work. Registered as three post-operation, synchronous steps of defraimp_importapplication, each filtering on
    /// defraimp_placeoforiginid and defraimp_primaryimporternotificationid: Create with a PostImage, Update with a
    /// PreImage and a PostImage on the Target, and Delete with a PreImage.
    /// </summary>
    public sealed class ImporterNotificationCountManager : PluginBase<ImporterNotificationCountManagerHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="ImporterNotificationCountManager"/> class.</summary>
        public ImporterNotificationCountManager()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
