namespace Defra.Imports.Workflows.ImportApplication
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Automatically assesses the risk level of an import application based on its commodity and country of origin.
    /// The class name, the activity registration and the argument are retained;
    /// <see cref="AutomatedRiskLevelAssignmentHandler"/> adapts the argument and the application service does the work.
    /// </summary>
    public sealed class AutomatedRiskLevelAssignment : WorkflowActivityBase<AutomatedRiskLevelAssignmentHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="AutomatedRiskLevelAssignment"/> class.</summary>
        public AutomatedRiskLevelAssignment()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the import application to assess.</summary>
        [Input("Import Application")]
        [ReferenceTarget("defraimp_importapplication")]
        [RequiredArgument]
        public InArgument<EntityReference> ImportApplication { get; set; }
    }
}
