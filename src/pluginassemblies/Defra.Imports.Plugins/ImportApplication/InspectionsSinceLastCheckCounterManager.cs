namespace Defra.Imports.Plugins.ImportApplication
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Keeps the number of applications since the last inspection of a place of origin up to date as an import
    /// application moves to completion or back. The class name is retained for the registered step;
    /// <see cref="InspectionsSinceLastCheckCounterManagerHandler"/> adapts it and the shared application service does
    /// the work. Registered as one post-operation, synchronous Update step of defraimp_importapplication, filtering on
    /// defraimp_movetocompletion, with a PreImage and a PostImage on the Target.
    /// </summary>
    public sealed class InspectionsSinceLastCheckCounterManager : PluginBase<InspectionsSinceLastCheckCounterManagerHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="InspectionsSinceLastCheckCounterManager"/> class.</summary>
        public InspectionsSinceLastCheckCounterManager()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
