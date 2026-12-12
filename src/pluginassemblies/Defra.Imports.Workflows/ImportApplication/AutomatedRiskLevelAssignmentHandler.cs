namespace Defra.Imports.Workflows.ImportApplication
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the import application argument of the <see cref="AutomatedRiskLevelAssignment"/> activity to the
    /// <see cref="IAutomatedRiskLevelAssigner"/>. Any failure is not caught, as the legacy activity did not catch it.
    /// </summary>
    public sealed class AutomatedRiskLevelAssignmentHandler : IWorkflowActivityHandler
    {
        private readonly AutomatedRiskLevelAssignment activity;
        private readonly CodeActivityContext context;
        private readonly IAutomatedRiskLevelAssigner assigner;

        /// <summary>Initializes a new instance of the <see cref="AutomatedRiskLevelAssignmentHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="assigner">The automated risk level assigner.</param>
        public AutomatedRiskLevelAssignmentHandler(
            AutomatedRiskLevelAssignment activity,
            CodeActivityContext context,
            IAutomatedRiskLevelAssigner assigner)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.assigner = assigner ?? throw new ArgumentNullException(nameof(assigner));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The argument is required, so the workflow runtime has already rejected a missing or null value.
            var importApplication = this.activity.ImportApplication.Get(this.context);
            this.assigner.Assign(importApplication.Id);
        }
    }
}
