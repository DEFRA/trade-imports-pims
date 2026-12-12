namespace Defra.Imports.Workflows.ImporterNotification
{
    using System.Activities;
    using Defra.Imports.Infrastructure.Workflows;
    using Microsoft.Xrm.Sdk.Workflow;

    /// <summary>
    /// Creates or updates an importer notification and its related records from an ASB message received from the INS
    /// portal. The class name, the activity registration and the arguments are retained;
    /// <see cref="UpsertImporterNotificationHandler"/> adapts the arguments and the application service does the work.
    /// </summary>
    public sealed class UpsertImporterNotification : WorkflowActivityBase<UpsertImporterNotificationHandler>
    {
        /// <summary>Initializes a new instance of the <see cref="UpsertImporterNotification"/> class.</summary>
        public UpsertImporterNotification()
            : base(WorkflowCompositionRoot.Root)
        {
        }

        /// <summary>
        /// Gets or sets the ASB message received from INS portal.
        /// </summary>
        [Input("ASBMessage")]
        [RequiredArgument]
        public InArgument<string> ASBMessage { get; set; }

        /// <summary>
        /// Gets or sets the response.
        /// </summary>
        [Output("Response")]
        [RequiredArgument]
        public OutArgument<bool> Response { get; set; }

        /// <summary>
        /// Gets or sets the response message.
        /// </summary>
        [Output("Message")]
        [RequiredArgument]
        public OutArgument<string> Message { get; set; }

        /// <summary>
        /// Gets or sets the category of the response.
        /// </summary>
        [Output("Category")]
        [RequiredArgument]
        public OutArgument<string> Category { get; set; }
    }
}
