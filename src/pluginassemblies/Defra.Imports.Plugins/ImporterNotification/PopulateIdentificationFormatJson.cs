namespace Defra.Imports.Plugins.ImporterNotification
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Formats the commodity complements and the identification of animals of an importer notification as text. The
    /// class name is retained for the registered steps; <see cref="PopulateIdentificationFormatJsonHandler"/> adapts
    /// the step and the shared application service does the work. Registered as pre-operation, synchronous steps on
    /// Create (filtering on defraimp_importernotificationid, no image) and Update (filtering on
    /// defraimp_identificationofanimalstext and defraimp_commoditycomplementstext, with a PreImage of the same two
    /// attributes) of defraimp_importernotification.
    /// </summary>
    public sealed class PopulateIdentificationFormatJson : PluginBase<PopulateIdentificationFormatJsonHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateIdentificationFormatJson"/> class.</summary>
        public PopulateIdentificationFormatJson()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
