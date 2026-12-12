namespace Defra.Imports.Xrm.Workflows
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Flags an import application as P1 for inspection once the count of import applications has reached the
    /// inspection coverage count, and then resets the count. Despite its name nothing is random. The class name, its
    /// namespace (which differs from the folder), the activity registration and the argument are retained;
    /// <see cref="RandomRiskAssessmentHandler"/> adapts the argument and the application service does the work.
    /// </summary>
    public sealed class RandomRiskAssessment : WorkflowActivityBase<RandomRiskAssessmentHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="RandomRiskAssessment"/> class.</summary>
        public RandomRiskAssessment()
            : base(Defra.Imports.Workflows.WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the import application to assess.</summary>
        // The legacy activity did not mark this argument as required, so none is declared here.
        [Input("Import Application")]
        [ReferenceTarget("defraimp_importapplication")]
        public InArgument<EntityReference> ImportApplication { get; set; }
    }
}
