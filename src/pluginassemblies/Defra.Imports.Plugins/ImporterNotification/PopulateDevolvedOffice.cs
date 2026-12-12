namespace Defra.Imports.Plugins.ImporterNotification
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Sets the devolved office of an importer notification from its place of destination postcode. The class name is
    /// retained for the registered steps; <see cref="PopulateDevolvedOfficeHandler"/> adapts the step and the shared
    /// application service does the work. Registered as pre-operation, synchronous steps on Create (filtering on
    /// defraimp_importernotificationid) and Update (filtering on defraimp_placeofdestinationaddresspostalzipcode) of
    /// defraimp_importernotification, with no images.
    /// </summary>
    public sealed class PopulateDevolvedOffice : PluginBase<PopulateDevolvedOfficeHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateDevolvedOffice"/> class.</summary>
        public PopulateDevolvedOffice()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
