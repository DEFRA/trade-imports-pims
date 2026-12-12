namespace Defra.Imports.Plugins.ImportQuery
{
    using Defra.Imports.Infrastructure.Plugins;

    /// <summary>
    /// Copies the notes of the import query that a new import query was cloned from. The class name is retained for the
    /// registered step; <see cref="CloneProcessesImportQueryHandler"/> adapts the step and the application service does
    /// the work. Registered as a post-operation, synchronous Create step of defraimp_importquery (filtering on
    /// activityid, no images).
    /// </summary>
    public sealed class CloneProcessesImportQuery : PluginBase<CloneProcessesImportQueryHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="CloneProcessesImportQuery"/> class.</summary>
        public CloneProcessesImportQuery()
            : base(PluginCompositionRoot.Root)
        {
        }
    }
}
