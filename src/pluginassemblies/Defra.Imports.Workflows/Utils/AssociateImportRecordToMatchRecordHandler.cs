namespace Defra.Imports.Workflows.Utils
{
    using System;
    using System.Activities;
    using Defra.Imports.Application.MatchRecords;
    using Defra.Imports.Infrastructure.Workflows;

    /// <summary>
    /// Adapts the arguments of the <see cref="AssociateImportRecordToMatchRecord"/> activity to the
    /// <see cref="IMatchRecordAssociator"/>. Any failure is not caught, as the legacy activity did not catch it.
    /// </summary>
    public sealed class AssociateImportRecordToMatchRecordHandler : IWorkflowActivityHandler
    {
        private readonly AssociateImportRecordToMatchRecord activity;
        private readonly CodeActivityContext context;
        private readonly IMatchRecordAssociator associator;

        /// <summary>Initializes a new instance of the <see cref="AssociateImportRecordToMatchRecordHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="associator">The match record associator.</param>
        public AssociateImportRecordToMatchRecordHandler(
            AssociateImportRecordToMatchRecord activity,
            CodeActivityContext context,
            IMatchRecordAssociator associator)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.associator = associator ?? throw new ArgumentNullException(nameof(associator));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its arguments in this order, so the first missing one is the one named.
            var relationshipName = GetRequired(this.activity.RelationshipName.Get(this.context), nameof(this.activity.RelationshipName));
            var matchRecord = GetRequired(this.activity.MatchRecord.Get(this.context), nameof(this.activity.MatchRecord));
            var importRecord = GetRequired(this.activity.ImportRecord.Get(this.context), nameof(this.activity.ImportRecord));

            this.associator.Associate(importRecord, matchRecord, relationshipName);
        }

        private static T GetRequired<T>(T value, string argumentName)
            where T : class
        {
            // An empty string counts as missing, as it did in the legacy argument extension.
            if (value == null || (value is string text && text.Length == 0))
            {
                throw new ArgumentNullException(argumentName);
            }

            return value;
        }
    }
}
