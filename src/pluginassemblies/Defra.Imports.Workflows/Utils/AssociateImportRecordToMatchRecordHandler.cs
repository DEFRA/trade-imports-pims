namespace Defra.Imports.Workflows.Utils
{
    using System;
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;

    /// <summary>
    /// Associates the match record with the import record, as the <see cref="AssociateImportRecordToMatchRecord"/>
    /// activity did. There is no business rule to separate from the host, so the single request is made here and no
    /// application service is used. Any failure is not caught, as the legacy activity did not catch it.
    /// </summary>
    public sealed class AssociateImportRecordToMatchRecordHandler : IWorkflowActivityHandler
    {
        private readonly AssociateImportRecordToMatchRecord activity;
        private readonly CodeActivityContext context;
        private readonly IOrganizationService service;

        /// <summary>Initializes a new instance of the <see cref="AssociateImportRecordToMatchRecordHandler"/> class.</summary>
        /// <param name="activity">The exact host-created activity instance for this invocation.</param>
        /// <param name="context">The current workflow execution context.</param>
        /// <param name="service">The organisation service of the current invocation.</param>
        public AssociateImportRecordToMatchRecordHandler(
            AssociateImportRecordToMatchRecord activity,
            CodeActivityContext context,
            IOrganizationService service)
        {
            this.activity = activity ?? throw new ArgumentNullException(nameof(activity));
            this.context = context ?? throw new ArgumentNullException(nameof(context));
            this.service = service ?? throw new ArgumentNullException(nameof(service));
        }

        /// <inheritdoc/>
        public void Execute()
        {
            // The legacy activity checked its arguments in this order, so the first missing one is the one named.
            var relationshipName = GetRequired(this.activity.RelationshipName.Get(this.context), nameof(this.activity.RelationshipName));
            var matchRecord = GetRequired(this.activity.MatchRecord.Get(this.context), nameof(this.activity.MatchRecord));
            var importRecord = GetRequired(this.activity.ImportRecord.Get(this.context), nameof(this.activity.ImportRecord));

            // For later investigation, preserved from the legacy activity: neither reference is checked against the
            // tables that the relationship joins (the argument reference target is a designer hint only), no entity
            // role is given so a self-referential relationship takes the platform default, and nothing checks
            // whether the records are already associated, so a repeat is left to fault in Dataverse.
            this.service.Associate(
                importRecord.LogicalName,
                importRecord.Id,
                new Relationship(relationshipName),
                new EntityReferenceCollection { matchRecord });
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
