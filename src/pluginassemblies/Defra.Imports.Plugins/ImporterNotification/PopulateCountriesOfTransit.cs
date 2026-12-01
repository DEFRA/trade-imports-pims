namespace Defra.Imports.Plugins.ImporterNotification
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Replaces the countries of transit of an importer notification with the countries that its route transiting
    /// states name. The class name is retained for the registered steps; <see cref="PopulateCountriesOfTransitHandler"/>
    /// adapts the step and the shared application service does the work. Registered as post-operation steps on
    /// defraimp_importernotification: Create, asynchronous, filtering on defraimp_importernotificationid; and Update,
    /// synchronous, filtering on defraimp_routetransitingstates. Neither has images.
    /// </summary>
    public sealed class PopulateCountriesOfTransit : PluginBase<PopulateCountriesOfTransitHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateCountriesOfTransit"/> class.</summary>
        public PopulateCountriesOfTransit()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
