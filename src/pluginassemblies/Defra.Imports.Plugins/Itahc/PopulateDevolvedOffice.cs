namespace Defra.Imports.Plugins.Itahc
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Sets the devolved office of an ITAHC or a DOCOM from its place of destination postcode. The class name is
    /// retained for the registered steps; <see cref="PopulateDevolvedOfficeHandler"/> adapts the step and the shared
    /// application service does the work. Registered as pre-operation, synchronous steps on Create (filtering on the
    /// identifier of the record) and Update (filtering on defraimp_placeofdestinationaddresspostcode) of
    /// defraimp_itahc and defraimp_docom, with no images.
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
