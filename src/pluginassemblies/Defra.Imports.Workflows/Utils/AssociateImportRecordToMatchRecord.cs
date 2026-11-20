namespace Defra.Imports.Workflows.Utils
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Associates an import record with a match record through a named relationship. The class name, the activity
    /// registration and the arguments are retained; <see cref="AssociateImportRecordToMatchRecordHandler"/> adapts
    /// the arguments and the application service makes the association.
    /// </summary>
    public sealed class AssociateImportRecordToMatchRecord : WorkflowActivityBase<AssociateImportRecordToMatchRecordHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="AssociateImportRecordToMatchRecord"/> class.</summary>
        public AssociateImportRecordToMatchRecord()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the schema name of the relationship between the import record and the match record.</summary>
        [Input("Relationship Logical Name")]
        [RequiredArgument]
        public InArgument<string> RelationshipName { get; set; }

        /// <summary>Gets or sets the match record to associate.</summary>
        [Input("The Match Record")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_matchrecord")]
        public InArgument<EntityReference> MatchRecord { get; set; }

        /// <summary>Gets or sets the import record to associate the match record with.</summary>
        [Input("Import Record")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importapplication")]
        public InArgument<EntityReference> ImportRecord { get; set; }
    }
}
