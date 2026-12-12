namespace Defra.Imports.Workflows.MatchRecord
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Maps fields from an importer notification to an import record using the sections of a mapping web resource that
    /// a match record chooses. The class name, the activity registration and the arguments are retained;
    /// <see cref="PopulateImportRecordFromImporterNotificationHandler"/> adapts the arguments and the shared
    /// application service copies the fields.
    /// </summary>
    public sealed class PopulateImportRecordFromImporterNotification : WorkflowActivityBase<PopulateImportRecordFromImporterNotificationHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="PopulateImportRecordFromImporterNotification"/> class.</summary>
        public PopulateImportRecordFromImporterNotification()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the match record that holds the flags that choose the sections to copy.</summary>
        [Input("The Match Record that is calling this workflow")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_matchrecord")]
        public InArgument<EntityReference> MatchRecord { get; set; }

        /// <summary>Gets or sets the importer notification to copy fields from.</summary>
        [Input("Importer Notification Record to copy from")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importernotification")]
        public InArgument<EntityReference> ImporterNotificationToMapFrom { get; set; }

        /// <summary>Gets or sets the import record to copy fields to.</summary>
        [Input("Import Record to copy to")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importapplication")]
        public InArgument<EntityReference> ImportRecordToMapTo { get; set; }

        /// <summary>Gets or sets the web resource that holds the mapping file.</summary>
        [Input("Field Mapping XML Web Resource")]
        [RequiredArgument]
        [ReferenceTarget("webresource")]
        public InArgument<EntityReference> FieldMappingResource { get; set; }

        /// <summary>Gets or sets a value indicating whether a value that the import record already holds is replaced.</summary>
        [Input("Overwrite existing fields?")]
        [RequiredArgument]
        public InArgument<bool> OverwriteExistingFields { get; set; }
    }
}
