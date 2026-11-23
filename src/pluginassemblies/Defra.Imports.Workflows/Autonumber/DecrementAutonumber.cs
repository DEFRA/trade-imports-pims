namespace Defra.Imports.Workflows.Autonumber
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Decrements the autonumber counter with the specified key by one. The class name, the activity
    /// registration and the argument are retained; <see cref="DecrementAutonumberHandler"/> adapts the argument and the
    /// shared <see cref="Defra.Imports.Application.InspectionRequirements.AutonumberCounters"/> does the work.
    /// </summary>
    public sealed class DecrementAutonumber : WorkflowActivityBase<DecrementAutonumberHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="DecrementAutonumber"/> class.</summary>
        public DecrementAutonumber()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the key of the autonumber counter.</summary>
        [Input("Autonumber Counter Name")]
        [RequiredArgument]
        public InArgument<string> AutonumberCounterName { get; set; }
    }
}
