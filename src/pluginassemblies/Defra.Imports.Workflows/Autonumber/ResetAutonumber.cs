namespace Defra.Imports.Workflows.Autonumber
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Resets the autonumber counter with the specified key to zero. The class name, the activity
    /// registration and the argument are retained; <see cref="ResetAutonumberHandler"/> adapts the argument and the
    /// shared <see cref="Defra.Imports.Application.InspectionRequirements.AutonumberCounters"/> does the work.
    /// </summary>
    public sealed class ResetAutonumber : WorkflowActivityBase<ResetAutonumberHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="ResetAutonumber"/> class.</summary>
        public ResetAutonumber()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the key of the autonumber counter.</summary>
        [Input("Autonumber Counter Name")]
        [RequiredArgument]
        public InArgument<string> AutonumberCounterName { get; set; }
    }
}
