namespace Defra.Imports.Xrm.Workflows
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.RiskAssessments;
    using Defra.Imports.Infrastructure.Logging;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the import application argument of the <see cref="RandomRiskAssessment"/> activity to the
    /// <see cref="IRandomRiskAssessor"/>. Every failure, including a missing argument, is traced and swallowed, as the
    /// legacy activity did, so the calling workflow carries on.
    /// </summary>
    public sealed class RandomRiskAssessmentHandler : IWorkflowActivityHandler
    {
        private readonly RandomRiskAssessment activity;
        private readonly CodeActivityContext context;
        private readonly IRandomRiskAssessor assessor;
        private readonly ILogWriter logWriter;

        /// <summary>Initializes a new instance of the <see cref="RandomRiskAssessmentHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="assessor">The random risk assessor.</param>
        /// <param name="logWriter">The writer for the invocation's trace.</param>
        public RandomRiskAssessmentHandler(
            RandomRiskAssessment activity,
            CodeActivityContext context,
            IRandomRiskAssessor assessor,
            ILogWriter logWriter)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.assessor = assessor ?? throw new ArgumentNullException(nameof(assessor));
            this.logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            this.logWriter.Log(Severity.Info, nameof(RandomRiskAssessment), "RandomRiskAssessment execution started");

            try
            {
                // TODO: every failure is swallowed, including a missing argument, a missing record and a service fault, so
                // a calling workflow cannot tell that no assessment was made. This is preserved from the legacy activity
                // and should be investigated. The messages are no longer timestamped by the activity itself.
                var importApplication = this.activity.ImportApplication.Get(this.context);
                this.assessor.Assess(importApplication.Id);
            }
            catch (Exception exception)
            {
                this.logWriter.Log(Severity.Error, nameof(RandomRiskAssessment), "Unhandled exception raised: " + exception);
            }
        }
    }
}
