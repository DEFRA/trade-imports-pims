namespace Defra.Imports.Plugins.Itahc
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Links an ITAHC or a DOCOM to the record that it replaces or is replaced by, from its replaced and replacing
    /// reference numbers. The class name is retained for the registered steps;
    /// <see cref="PopulateReplacesAndReplacedByHandler"/> adapts the step and the application service does the work.
    /// Registered as post-operation, synchronous steps on Create (filtering on the identifier of the record) and Update
    /// (filtering on defraimp_replacedreferencenumber and defraimp_replacingreferencenumber) of defraimp_itahc and
    /// defraimp_docom, with no images.
    /// </summary>
    public sealed class PopulateReplacesAndReplacedBy : PluginBase<PopulateReplacesAndReplacedByHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateReplacesAndReplacedBy"/> class.</summary>
        public PopulateReplacesAndReplacedBy()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
