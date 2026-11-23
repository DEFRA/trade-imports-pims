namespace Defra.Imports.Workflows.ImportApplication
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Is meant to decrement the counters on the place of origin of an import application. The class name, the
    /// activity registration and the argument are retained;
    /// <see cref="DecrementPlaceOfOriginCountersHandler"/> adapts the argument and the shared application service does
    /// the work, which is only to read the place of origin.
    /// </summary>
    public sealed class DecrementPlaceOfOriginCounters : WorkflowActivityBase<DecrementPlaceOfOriginCountersHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="DecrementPlaceOfOriginCounters"/> class.</summary>
        public DecrementPlaceOfOriginCounters()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the import application whose place of origin counters are to be decremented.</summary>
        [Input("Import Application")]
        [ReferenceTarget("defraimp_importapplication")]
        [RequiredArgument]
        public InArgument<EntityReference> ImportApplication { get; set; }
    }
}
