namespace Defra.Imports.Workflows
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Increments the autonumber counter with the specified key by one. The class name, the activity
    /// registration and the argument are retained; <see cref="IncrementAutonumberHandler"/> adapts the argument and the
    /// shared <see cref="Defra.Imports.Application.InspectionRequirements.AutonumberCounters"/> does the work.
    /// </summary>
    public sealed class IncrementAutonumber : WorkflowActivityBase<IncrementAutonumberHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="IncrementAutonumber"/> class.</summary>
        public IncrementAutonumber()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the key of the autonumber counter.</summary>
        [Input("Autonumber Counter Name")]
        [RequiredArgument]
        public InArgument<string> AutonumberCounterName { get; set; }
    }
}
