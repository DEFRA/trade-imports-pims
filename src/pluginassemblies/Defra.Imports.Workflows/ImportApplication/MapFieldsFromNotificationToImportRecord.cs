namespace Defra.Imports.Workflows.ImportApplication
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Maps fields from an importer notification to an import record using a mapping web resource. The class name, the
    /// activity registration and the arguments are retained; <see cref="MapFieldsFromNotificationToImportRecordHandler"/>
    /// adapts the arguments and the shared application service copies the fields.
    /// </summary>
    public sealed class MapFieldsFromNotificationToImportRecord : WorkflowActivityBase<MapFieldsFromNotificationToImportRecordHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="MapFieldsFromNotificationToImportRecord"/> class.</summary>
        public MapFieldsFromNotificationToImportRecord()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>Gets or sets the importer notification to copy fields from.</summary>
        [Input("Importer Notification Record to map fields from")]
        [RequiredArgument]
        [ReferenceTarget("defraimp_importernotification")]
        public InArgument<EntityReference> NotificationToMapFrom { get; set; }

        /// <summary>Gets or sets the import record to copy fields to.</summary>
        [Input("Import Record to map fields to")]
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
