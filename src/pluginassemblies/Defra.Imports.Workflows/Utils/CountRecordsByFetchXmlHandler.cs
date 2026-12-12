namespace Defra.Imports.Workflows.Utils
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.FetchXml;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Adapts the arguments of the <see cref="CountRecordsByFetchXml"/> activity to the
    /// <see cref="IFetchXmlRecordCounter"/> and sets the count. Any failure is not caught, as the legacy activity did
    /// not catch it.
    /// </summary>
    public sealed class CountRecordsByFetchXmlHandler : IWorkflowActivityHandler
    {
        private readonly CountRecordsByFetchXml activity;
        private readonly CodeActivityContext context;
        private readonly IWorkflowContext workflowContext;
        private readonly IFetchXmlRecordCounter counter;

        /// <summary>Initializes a new instance of the <see cref="CountRecordsByFetchXmlHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="workflowContext">The workflow execution context, which names the primary record.</param>
        /// <param name="counter">The shared record counter.</param>
        public CountRecordsByFetchXmlHandler(
            CountRecordsByFetchXml activity,
            CodeActivityContext context,
            IWorkflowContext workflowContext,
            IFetchXmlRecordCounter counter)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.workflowContext = workflowContext ?? throw new ArgumentNullException(nameof(workflowContext));
            this.counter = counter ?? throw new ArgumentNullException(nameof(counter));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its required arguments in this order, so the first missing one is named.
            var entitySchemaName = GetRequired(this.activity.EntitySchemaName.Get(this.context), nameof(this.activity.EntitySchemaName));
            var fetchXmlConditions = GetRequired(this.activity.FetchXmlConditions.Get(this.context), nameof(this.activity.FetchXmlConditions));
            var fetchXmlLinkEntities = this.activity.FetchXmlLinkEntities.Get(this.context);

            var primaryEntity = new EntityReference(this.workflowContext.PrimaryEntityName, this.workflowContext.PrimaryEntityId);

            this.activity.Count.Set(this.context, this.counter.Count(entitySchemaName, fetchXmlConditions, fetchXmlLinkEntities, primaryEntity));
        }

        private static string GetRequired(string value, string argumentName)
        {
            // An empty string counts as missing, as it did in the legacy argument extension.
            if (string.IsNullOrEmpty(value))
            {
                throw new ArgumentNullException(argumentName);
            }

            return value;
        }
    }
}
