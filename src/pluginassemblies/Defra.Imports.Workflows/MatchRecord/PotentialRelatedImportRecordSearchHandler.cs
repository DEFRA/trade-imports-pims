namespace Defra.Imports.Workflows.MatchRecord
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Adapts the arguments of the <see cref="PotentialRelatedImportRecordSearch"/> activity to the
    /// <see cref="IPotentialRelatedImportRecordAssociator"/>. Any failure is not caught, as the legacy activity did
    /// not catch it.
    /// </summary>
    public sealed class PotentialRelatedImportRecordSearchHandler : IWorkflowActivityHandler
    {
        private readonly PotentialRelatedImportRecordSearch activity;
        private readonly CodeActivityContext context;
        private readonly IWorkflowContext workflowContext;
        private readonly IPotentialRelatedImportRecordAssociator associator;

        /// <summary>Initializes a new instance of the <see cref="PotentialRelatedImportRecordSearchHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="workflowContext">The workflow execution context, which names the primary record.</param>
        /// <param name="associator">The shared associator.</param>
        public PotentialRelatedImportRecordSearchHandler(
            PotentialRelatedImportRecordSearch activity,
            CodeActivityContext context,
            IWorkflowContext workflowContext,
            IPotentialRelatedImportRecordAssociator associator)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.workflowContext = workflowContext ?? throw new ArgumentNullException(nameof(workflowContext));
            this.associator = associator ?? throw new ArgumentNullException(nameof(associator));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its arguments in this order, so the first missing one is the one named.
            var itahc = GetRequired(this.activity.ITAHC.Get(this.context), nameof(this.activity.ITAHC));
            var importerNotification = GetRequired(this.activity.ImporterNotification.Get(this.context), nameof(this.activity.ImporterNotification));

            var primaryEntity = new EntityReference(this.workflowContext.PrimaryEntityName, this.workflowContext.PrimaryEntityId);

            this.associator.Associate(primaryEntity, itahc, importerNotification);
        }

        private static EntityReference GetRequired(EntityReference value, string argumentName)
        {
            return value ?? throw new ArgumentNullException(argumentName);
        }
    }
}
