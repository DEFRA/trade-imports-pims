namespace Defra.Imports.Workflows.MatchRecord
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Finds the import applications that potentially relate to a match record and associates them with it. The class
    /// name, the activity registration and the arguments are retained;
    /// <see cref="PotentialRelatedImportRecordSearchHandler"/> adapts the arguments and the shared application
    /// service does the work.
    /// </summary>
    public sealed class PotentialRelatedImportRecordSearch : WorkflowActivityBase<PotentialRelatedImportRecordSearchHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PotentialRelatedImportRecordSearch"/> class.</summary>
        public PotentialRelatedImportRecordSearch()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the ITAHC whose import applications are potentially related.</summary>
        [Input("ITAHC")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_itahc")]
        public InArgument<EntityReference> ITAHC { get; set; }

        /// <summary>Gets or sets the importer notification whose import applications are potentially related.</summary>
        [Input("Importer Notification")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importernotification")]
        public InArgument<EntityReference> ImporterNotification { get; set; }
    }
}
