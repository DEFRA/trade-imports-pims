namespace Defra.Imports.Plugins.ImporterNotification
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Sets the imp type lookup of an importer notification from the imp type code that it holds. The class name is
    /// retained for the registered steps; <see cref="PopulateImpTypeHandler"/> adapts the step and the shared
    /// application service does the work. Registered as pre-operation, synchronous steps on Create (filtering on
    /// defraimp_importernotificationid) and Update (filtering on defraimp_imptype) of defraimp_importernotification,
    /// with no images.
    /// </summary>
    public sealed class PopulateImpType : PluginBase<PopulateImpTypeHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateImpType"/> class.</summary>
        public PopulateImpType()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
