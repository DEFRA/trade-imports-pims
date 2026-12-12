namespace Defra.Imports.Plugins.Itahc
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Formats the commodity id types of an ITAHC from the commodity complements and identification of animals JSON that
    /// it holds. The class name is retained for the registered steps; <see cref="PopulateIntegrationFormattedValuesHandler"/>
    /// adapts the step and the application service does the work. Registered as pre-operation, synchronous steps on
    /// Create (filtering on defraimp_itahcid) and Update (filtering on defraimp_commoditycomplementstext and
    /// defraimp_identificationofanimalstext) of defraimp_itahc. The Update step has the image PreImage, with the same two
    /// attributes and defraimp_speciesnomination.
    /// </summary>
    public sealed class PopulateIntegrationFormattedValues : PluginBase<PopulateIntegrationFormattedValuesHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateIntegrationFormattedValues"/> class.</summary>
        public PopulateIntegrationFormattedValues()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
